using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Dtos;
using StudentFeeLedger.Api.Entities;
using StudentFeeLedger.Api.Middleware;

namespace StudentFeeLedger.Api.Services;

/// <summary>
/// Branches and programs. Program listings are read-heavy (enrollment, setup pages),
/// so they are cached in Redis with a short TTL and explicit invalidation on writes.
/// </summary>
public class CatalogService
{
    private const string BranchesCacheKey = "catalog:branches:v1";
    private const string ProgramsCacheKey = "catalog:programs:v1";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);

    private readonly AppDbContext _db;
    private readonly ICacheService _cache;

    public CatalogService(AppDbContext db, ICacheService cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<IReadOnlyList<BranchDto>> GetBranchesAsync()
    {
        var cached = await _cache.GetAsync<List<BranchDto>>(BranchesCacheKey);
        if (cached is not null)
            return cached;

        var branches = await _db.Branches.AsNoTracking()
            .OrderBy(b => b.Code)
            .Select(b => new BranchDto(b.Id, b.Code, b.Name))
            .ToListAsync();

        await _cache.SetAsync(BranchesCacheKey, branches, CacheTtl);
        return branches;
    }

    public async Task<BranchDto> CreateBranchAsync(CreateBranchRequest request)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw ApiException.BadRequest("INVALID_NAME", "Branch name is required.");

        var code = request.Code?.Trim();
        if (!string.IsNullOrWhiteSpace(code))
        {
            if (code.Length != 2 || !code.All(char.IsDigit))
                throw ApiException.BadRequest("INVALID_BRANCH_CODE", "Branch code must be exactly two digits.");
        }
        else
        {
            code = await NextBranchCodeAsync();
        }

        if (await _db.Branches.AnyAsync(b => b.Code == code))
            throw ApiException.Conflict("BRANCH_CODE_TAKEN", $"Branch code {code} is already in use.");

        var branch = new Branch { Name = name, Code = code };
        _db.Branches.Add(branch);
        await _db.SaveChangesAsync();

        await _cache.RemoveAsync(BranchesCacheKey);
        return new BranchDto(branch.Id, branch.Code, branch.Name);
    }

    private async Task<string> NextBranchCodeAsync()
    {
        var codes = await _db.Branches.AsNoTracking().Select(b => b.Code).ToListAsync();
        var max = codes.Select(c => int.TryParse(c, out var v) ? v : 0).DefaultIfEmpty(0).Max();
        var next = max + 1;
        if (next > 99)
            throw ApiException.BadRequest("BRANCH_LIMIT", "A maximum of 99 branches is supported (2-digit branch codes).");
        return next.ToString("D2");
    }

    public async Task<IReadOnlyList<ProgramDto>> GetProgramsAsync()
    {
        var cached = await _cache.GetAsync<List<ProgramDto>>(ProgramsCacheKey);
        if (cached is not null)
            return cached;

        var programs = await _db.Programs.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new ProgramDto(
                p.Id,
                p.Name,
                p.Courses.OrderBy(c => c.Name)
                    .Select(c => new CourseDto(c.Id, c.Name, c.CurrentFee))
                    .ToList()))
            .ToListAsync();

        await _cache.SetAsync(ProgramsCacheKey, programs, CacheTtl);
        return programs;
    }

    public async Task<ProgramDto> CreateProgramAsync(CreateProgramRequest request)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw ApiException.BadRequest("INVALID_NAME", "Program name is required.");

        var courseRequests = request.Courses ?? new List<CreateCourseRequest>();
        if (courseRequests.Count == 0)
            throw ApiException.BadRequest("NO_COURSES", "A program must have at least one course.");

        var program = new TrainingProgram { Name = name };
        foreach (var c in courseRequests)
        {
            var courseName = c.Name?.Trim();
            if (string.IsNullOrWhiteSpace(courseName))
                throw ApiException.BadRequest("INVALID_COURSE", "Course name is required.");
            if (c.Fee < 0)
                throw ApiException.BadRequest("INVALID_FEE", "Course fee cannot be negative.");

            program.Courses.Add(new Course { Name = courseName, CurrentFee = c.Fee });
        }

        _db.Programs.Add(program);
        await _db.SaveChangesAsync();

        await _cache.RemoveAsync(ProgramsCacheKey);
        return new ProgramDto(
            program.Id,
            program.Name,
            program.Courses.OrderBy(c => c.Name)
                .Select(c => new CourseDto(c.Id, c.Name, c.CurrentFee))
                .ToList());
    }

    public async Task<CourseDto> UpdateCourseFeeAsync(Guid courseId, UpdateCourseFeeRequest request)
    {
        if (request.Fee < 0)
            throw ApiException.BadRequest("INVALID_FEE", "Course fee cannot be negative.");

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId)
            ?? throw ApiException.NotFound("COURSE_NOT_FOUND", "Course not found.");

        course.CurrentFee = request.Fee;
        course.UpdatedAtUtc = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Utc);
        await _db.SaveChangesAsync();

        await _cache.RemoveAsync(ProgramsCacheKey);
        return new CourseDto(course.Id, course.Name, course.CurrentFee);
    }
}
