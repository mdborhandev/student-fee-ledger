using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Dtos;
using StudentFeeLedger.Api.Entities;
using StudentFeeLedger.Api.Middleware;

namespace StudentFeeLedger.Api.Services;

public class StudentService
{
    private readonly AppDbContext _db;
    private readonly ILogger<StudentService> _logger;

    public StudentService(AppDbContext db, ILogger<StudentService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<StudentDetailDto> EnrollAsync(EnrollStudentRequest request)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw ApiException.BadRequest("INVALID_NAME", "Student name is required.");
        if (string.IsNullOrWhiteSpace(request.Mobile))
            throw ApiException.BadRequest("INVALID_MOBILE", "Mobile number is required.");

        ValidateDiscount(request.DiscountPercentage);

        var branch = await _db.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BranchId)
            ?? throw ApiException.BadRequest("INVALID_BRANCH", "The selected branch does not exist.");

        var program = await _db.Programs.AsNoTracking()
            .Include(p => p.Courses)
            .FirstOrDefaultAsync(p => p.Id == request.ProgramId)
            ?? throw ApiException.BadRequest("INVALID_PROGRAM", "The selected program does not exist.");

        var courseIds = (request.CourseIds ?? new List<Guid>()).Distinct().ToList();
        if (courseIds.Count == 0)
            throw ApiException.BadRequest("NO_COURSES", "Select at least one course.");

        var selected = program.Courses.Where(c => courseIds.Contains(c.Id)).ToList();
        if (selected.Count != courseIds.Count)
            throw ApiException.BadRequest("INVALID_COURSE", "One or more selected courses do not belong to the chosen program.");

        var allocation = FinancialCalculator.Allocate(
            selected.Select(c => new CourseFeeInput(c.Id, c.Name, c.CurrentFee)).ToList(),
            request.DiscountPercentage);

        var student = new Student
        {
            Name = name,
            Mobile = request.Mobile.Trim(),
            BranchId = branch.Id,
            ProgramId = program.Id,
            DiscountPercentage = request.DiscountPercentage
        };

        foreach (var a in allocation.Courses)
        {
            student.EnrollmentCourses.Add(new EnrollmentCourse
            {
                CourseId = a.CourseId,
                CourseName = a.CourseName,
                OriginalFee = a.OriginalFee,
                DiscountAmount = a.DiscountAmount,
                PayableAmount = a.PayableAmount
            });
        }

        _db.Students.Add(student);
        await _db.SaveChangesAsync();

        _logger.LogInformation("Enrolled student {StudentId} in program {ProgramId} with total payable {Payable}.",
            student.Id, program.Id, allocation.TotalPayable);

        return await GetDetailAsync(student.Id);
    }

    public async Task<IReadOnlyList<StudentListItemDto>> ListAsync(string? search)
    {
        var query = _db.Students.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = $"%{search.Trim()}%";
            query = query.Where(s => EF.Functions.ILike(s.Name, term) || EF.Functions.ILike(s.Mobile, term));
        }

        var raw = await query
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.Mobile,
                ProgramName = s.Program.Name,
                BranchName = s.Branch.Name,
                TotalPayable = s.EnrollmentCourses.Sum(ec => ec.PayableAmount),
                TotalCollected = _db.Payments
                    .Where(p => p.StudentId == s.Id && !p.IsReversed)
                    .Sum(p => (int?)p.Amount) ?? 0
            })
            .OrderBy(s => s.Name)
            .ToListAsync();

        return raw
            .Select(s => new StudentListItemDto(
                s.Id, s.Name, s.Mobile, s.ProgramName, s.BranchName,
                s.TotalPayable, s.TotalCollected, s.TotalPayable - s.TotalCollected))
            .ToList();
    }

    public async Task<StudentDetailDto> GetDetailAsync(Guid studentId)
    {
        var student = await _db.Students.AsNoTracking()
            .Include(s => s.Branch)
            .Include(s => s.Program)
            .Include(s => s.EnrollmentCourses)
            .Include(s => s.Payments).ThenInclude(p => p.Branch)
            .Include(s => s.Payments).ThenInclude(p => p.Reversal!).ThenInclude(r => r.ReversedBranch)
            .FirstOrDefaultAsync(s => s.Id == studentId)
            ?? throw ApiException.NotFound("STUDENT_NOT_FOUND", "Student not found.");

        var courses = student.EnrollmentCourses
            .OrderBy(ec => ec.CourseName)
            .Select(ec => new EnrollmentCourseDto(ec.CourseId, ec.CourseName, ec.OriginalFee, ec.DiscountAmount, ec.PayableAmount))
            .ToList();

        var totalFee = courses.Sum(c => c.OriginalFee);
        var totalDiscount = courses.Sum(c => c.DiscountAmount);
        var totalPayable = courses.Sum(c => c.PayableAmount);
        var totalCollected = student.Payments.Where(p => !p.IsReversed).Sum(p => p.Amount);
        var currentDue = totalPayable - totalCollected;

        var payments = student.Payments
            .OrderByDescending(p => p.ReceivedAtUtc)
            .Select(p => new PaymentDto(
                p.Id,
                p.StudentId,
                p.ReceiptNumber,
                p.Amount,
                DateTime.SpecifyKind(p.ReceivedAtUtc, DateTimeKind.Utc),
                p.BranchId,
                p.Branch.Name,
                p.IsReversed ? "REVERSED" : "COMPLETED",
                p.Reversal is null ? null : new ReversalDto(
                    p.Reversal.Id,
                    p.Reversal.Reason,
                    DateTime.SpecifyKind(p.Reversal.ReversedAtUtc, DateTimeKind.Utc),
                    p.Reversal.ReversedBranchId,
                    p.Reversal.ReversedBranch.Name,
                    p.Amount)))
            .ToList();

        return new StudentDetailDto(
            student.Id, student.Name, student.Mobile,
            student.BranchId, student.Branch.Name,
            student.ProgramId, student.Program.Name,
            student.DiscountPercentage,
            courses, totalFee, totalDiscount, totalPayable, totalCollected, currentDue, payments);
    }

    private static void ValidateDiscount(decimal percentage)
    {
        if (percentage < 0m || percentage > 100m)
            throw ApiException.BadRequest("INVALID_DISCOUNT", "Discount percentage must be between 0 and 100.");

        if (decimal.Round(percentage, 2) != percentage)
            throw ApiException.BadRequest("INVALID_DISCOUNT", "Discount percentage may have at most two decimal places.");
    }
}
