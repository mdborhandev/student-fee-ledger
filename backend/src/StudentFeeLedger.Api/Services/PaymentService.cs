using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Dtos;
using StudentFeeLedger.Api.Entities;
using StudentFeeLedger.Api.Middleware;

namespace StudentFeeLedger.Api.Services;

public class PaymentService
{
    private readonly AppDbContext _db;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(AppDbContext db, ILogger<PaymentService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PaymentDto> ReceiveAsync(Guid studentId, ReceivePaymentRequest request)
    {
        if (request.Amount <= 0)
            throw ApiException.BadRequest("INVALID_AMOUNT", "Payment amount must be greater than zero.");

        var receivedAtUtc = request.ReceivedAt?.UtcDateTime ?? DateTime.UtcNow;
        receivedAtUtc = DateTime.SpecifyKind(receivedAtUtc, DateTimeKind.Utc);
        // Allow a small clock-skew tolerance, but never a clearly future timestamp.
        if (receivedAtUtc > DateTime.UtcNow.AddSeconds(60))
            throw ApiException.BadRequest("FUTURE_DATE", "The payment date/time cannot be in the future.");

        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();

        await using var tx = await _db.Database.BeginTransactionAsync();

        // Fast path: the exact same submission was already processed.
        if (idempotencyKey is not null)
        {
            var existing = await FindByIdempotencyKeyAsync(idempotencyKey);
            if (existing is not null)
            {
                if (existing.StudentId != studentId)
                    throw ApiException.Conflict("IDEMPOTENCY_KEY_CONFLICT", "This idempotency key was used for a different student.");
                await tx.RollbackAsync();
                return existing;
            }
        }

        if (request.BranchId == Guid.Empty)
            throw ApiException.BadRequest("INVALID_BRANCH", "A receiving branch must be selected.");

        // Serialize all payment/reversal work for this student (DB row lock, instance-safe).
        var student = await _db.Students
            .FromSqlInterpolated($"SELECT * FROM \"Students\" WHERE \"Id\" = {studentId} FOR UPDATE")
            .SingleOrDefaultAsync()
            ?? throw ApiException.NotFound("STUDENT_NOT_FOUND", "Student not found.");

        var totalPayable = await _db.EnrollmentCourses
            .Where(ec => ec.StudentId == studentId)
            .SumAsync(ec => (int?)ec.PayableAmount) ?? 0;

        var totalCollected = await _db.Payments
            .Where(p => p.StudentId == studentId && !p.IsReversed)
            .SumAsync(p => (int?)p.Amount) ?? 0;

        var currentDue = totalPayable - totalCollected;
        if (request.Amount > currentDue)
        {
            throw ApiException.Unprocessable(
                "OVERPAYMENT",
                $"Payment amount {request.Amount} exceeds the current due of {Math.Max(currentDue, 0)}.",
                new { amount = request.Amount, currentDue = Math.Max(currentDue, 0) });
        }

        // Lock the branch row so receipt numbers are allocated gap-free even under concurrency.
        var branch = await _db.Branches
            .FromSqlInterpolated($"SELECT * FROM \"Branches\" WHERE \"Id\" = {request.BranchId} FOR UPDATE")
            .SingleOrDefaultAsync()
            ?? throw ApiException.BadRequest("INVALID_BRANCH", "The selected receiving branch does not exist.");

        if (branch.Code.Length != 2 || !branch.Code.All(char.IsDigit))
            throw new ApiException(500, "RECEIPT_CONFIG", "Branch code must be exactly two digits.");

        branch.LastReceiptSequence += 1;
        var receiptNumber = BuildReceiptNumber(branch.Code, branch.LastReceiptSequence);

        var payment = new Payment
        {
            StudentId = student.Id,
            BranchId = branch.Id,
            Amount = request.Amount,
            ReceivedAtUtc = receivedAtUtc,
            ReceiptNumber = receiptNumber,
            IdempotencyKey = idempotencyKey
        };

        _db.Payments.Add(payment);

        try
        {
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await tx.RollbackAsync();
            // Race on the idempotency key: the other request won. Return its result.
            if (idempotencyKey is not null)
            {
                var existing = await FindByIdempotencyKeyAsync(idempotencyKey);
                if (existing is not null)
                {
                    if (existing.StudentId != studentId)
                        throw ApiException.Conflict("IDEMPOTENCY_KEY_CONFLICT", "This idempotency key was used for a different student.");
                    return existing;
                }
            }
            throw ApiException.Conflict("PAYMENT_CONFLICT", "The payment could not be recorded due to a concurrent update. Please retry.");
        }

        _logger.LogInformation("Payment {Receipt} of {Amount} recorded for student {StudentId} at branch {BranchId}.",
            receiptNumber, payment.Amount, studentId, branch.Id);

        return MapPayment(payment, branch, null);
    }

    public async Task<PaymentDto> ReverseAsync(Guid paymentId, ReversePaymentRequest request)
    {
        var reason = request.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason))
            throw ApiException.BadRequest("REASON_REQUIRED", "A reversal reason is required.");
        if (reason.Length > 1000)
            throw ApiException.BadRequest("REASON_TOO_LONG", "The reversal reason is too long.");

        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();

        await using var tx = await _db.Database.BeginTransactionAsync();

        var paymentInfo = await _db.Payments.AsNoTracking()
            .Where(p => p.Id == paymentId)
            .Select(p => new { p.Id, p.StudentId })
            .SingleOrDefaultAsync()
            ?? throw ApiException.NotFound("PAYMENT_NOT_FOUND", "Payment not found.");

        // Same lock ordering as ReceiveAsync: student first.
        var student = await _db.Students
            .FromSqlInterpolated($"SELECT * FROM \"Students\" WHERE \"Id\" = {paymentInfo.StudentId} FOR UPDATE")
            .SingleOrDefaultAsync()
            ?? throw ApiException.NotFound("STUDENT_NOT_FOUND", "Student not found.");

        var payment = await _db.Payments
            .Include(p => p.Branch)
            .Include(p => p.Reversal!).ThenInclude(r => r.ReversedBranch)
            .SingleAsync(p => p.Id == paymentId);

        if (payment.Reversal is not null)
        {
            // Repeated submission with the same idempotency key is a no-op success.
            if (idempotencyKey is not null && payment.Reversal.IdempotencyKey == idempotencyKey)
            {
                await tx.RollbackAsync();
                return MapPayment(payment, payment.Branch, payment.Reversal);
            }

            throw ApiException.Conflict("ALREADY_REVERSED", "This payment has already been reversed.");
        }

        var reversalBranchId = request.ReversedBranchId ?? payment.BranchId;
        var reversalBranch = await _db.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == reversalBranchId)
            ?? throw ApiException.BadRequest("INVALID_BRANCH", "The reversal branch does not exist.");

        var now = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Utc);
        var reversal = new Reversal
        {
            PaymentId = payment.Id,
            Reason = reason,
            ReversedBranchId = reversalBranch.Id,
            ReversedAtUtc = now,
            IdempotencyKey = idempotencyKey
        };

        payment.IsReversed = true;
        _db.Reversals.Add(reversal);

        try
        {
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await tx.RollbackAsync();
            throw ApiException.Conflict("ALREADY_REVERSED", "This payment has already been reversed.");
        }

        _logger.LogInformation("Payment {PaymentId} reversed at branch {BranchId}. Reason: {Reason}",
            paymentId, reversalBranch.Id, reason);

        reversal.ReversedBranch = reversalBranch;
        return MapPayment(payment, payment.Branch, reversal);
    }

    private async Task<PaymentDto?> FindByIdempotencyKeyAsync(string key)
    {
        var payment = await _db.Payments.AsNoTracking()
            .Include(p => p.Branch)
            .Include(p => p.Reversal!).ThenInclude(r => r.ReversedBranch)
            .FirstOrDefaultAsync(p => p.IdempotencyKey == key);
        if (payment is null)
            return null;

        return MapPayment(payment, payment.Branch, payment.Reversal);
    }

    private static string BuildReceiptNumber(string branchCode, long sequence)
    {
        if (sequence > 99_999_999)
            throw new ApiException(500, "RECEIPT_EXHAUSTED", "The receipt sequence for this branch is exhausted.");
        return branchCode + sequence.ToString("D8");
    }

    private static PaymentDto MapPayment(Payment payment, Branch receivingBranch, Reversal? reversal) =>
        new(
            payment.Id,
            payment.StudentId,
            payment.ReceiptNumber,
            payment.Amount,
            DateTime.SpecifyKind(payment.ReceivedAtUtc, DateTimeKind.Utc),
            receivingBranch.Id,
            receivingBranch.Name,
            payment.IsReversed ? "REVERSED" : "COMPLETED",
            reversal is null ? null : new ReversalDto(
                reversal.Id,
                reversal.Reason,
                DateTime.SpecifyKind(reversal.ReversedAtUtc, DateTimeKind.Utc),
                reversal.ReversedBranchId,
                reversal.ReversedBranch?.Name ?? string.Empty,
                payment.Amount));
}
