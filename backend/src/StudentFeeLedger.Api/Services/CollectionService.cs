using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Dtos;
using StudentFeeLedger.Api.Middleware;

namespace StudentFeeLedger.Api.Services;

public class CollectionService
{
    private readonly AppDbContext _db;

    public CollectionService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<CollectionReportDto> GetDailyReportAsync(Guid branchId, DateOnly date)
    {
        var branch = await _db.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == branchId)
            ?? throw ApiException.NotFound("BRANCH_NOT_FOUND", "Branch not found.");

        // Dhaka calendar day -> UTC window, independent of the server timezone.
        var startUtc = BangladeshTime.StartOfDhakaDayUtc(date);
        var endUtc = BangladeshTime.EndOfDhakaDayUtc(date);

        var payments = await _db.Payments.AsNoTracking()
            .Where(p => p.BranchId == branchId && p.ReceivedAtUtc >= startUtc && p.ReceivedAtUtc < endUtc)
            .Select(p => new
            {
                p.Id,
                p.ReceiptNumber,
                p.Amount,
                p.ReceivedAtUtc,
                StudentName = p.Student.Name
            })
            .ToListAsync();

        // Reversals are reported on the reversal date, under the ORIGINAL payment's branch.
        var reversals = await _db.Reversals.AsNoTracking()
            .Where(r => r.Payment.BranchId == branchId && r.ReversedAtUtc >= startUtc && r.ReversedAtUtc < endUtc)
            .Select(r => new
            {
                r.PaymentId,
                r.Reason,
                r.ReversedAtUtc,
                r.Payment.ReceiptNumber,
                r.Payment.Amount,
                StudentName = r.Payment.Student.Name
            })
            .ToListAsync();

        var lines = new List<CollectionLineDto>(payments.Count + reversals.Count);

        lines.AddRange(payments.Select(p => new CollectionLineDto(
            "PAYMENT",
            p.ReceiptNumber,
            p.StudentName,
            p.Amount,
            p.Amount,
            DateTime.SpecifyKind(p.ReceivedAtUtc, DateTimeKind.Utc),
            p.Id,
            null)));

        lines.AddRange(reversals.Select(r => new CollectionLineDto(
            "REVERSAL",
            r.ReceiptNumber,
            r.StudentName,
            r.Amount,
            -r.Amount,
            DateTime.SpecifyKind(r.ReversedAtUtc, DateTimeKind.Utc),
            r.PaymentId,
            r.Reason)));

        lines = lines.OrderBy(l => l.TimestampUtc).ThenBy(l => l.ReceiptNumber).ToList();

        var totalPayments = payments.Sum(p => p.Amount);
        var totalReversals = reversals.Sum(r => r.Amount);

        return new CollectionReportDto(
            branch.Id,
            branch.Name,
            date.ToString("yyyy-MM-dd"),
            totalPayments,
            totalReversals,
            totalPayments - totalReversals,
            lines);
    }

    public async Task<BranchDueReportDto> GetBranchDueReportAsync(Guid branchId)
    {
        var branch = await _db.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == branchId)
            ?? throw ApiException.NotFound("BRANCH_NOT_FOUND", "Branch not found.");

        var students = await _db.Students.AsNoTracking()
            .Where(s => s.BranchId == branchId)
            .Select(s => new
            {
                ProgramName = s.Program.Name,
                TotalPayable = s.EnrollmentCourses.Sum(ec => ec.PayableAmount),
                TotalCollected = _db.Payments
                    .Where(p => p.StudentId == s.Id && !p.IsReversed)
                    .Sum(p => (int?)p.Amount) ?? 0
            })
            .ToListAsync();

        var programs = students
            .GroupBy(s => s.ProgramName)
            .Select(g => new ProgramDueDto(
                g.Key,
                g.Sum(s => s.TotalPayable),
                g.Sum(s => s.TotalCollected),
                g.Sum(s => s.TotalPayable - s.TotalCollected),
                g.Count()))
            .OrderByDescending(p => p.TotalDue)
            .ToList();

        return new BranchDueReportDto(
            branch.Id,
            branch.Name,
            programs.Sum(p => p.TotalDue),
            programs.Sum(p => p.TotalPayable),
            programs.Sum(p => p.TotalCollected),
            students.Count,
            programs);
    }
}
