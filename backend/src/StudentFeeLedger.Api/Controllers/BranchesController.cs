using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.Dtos;
using StudentFeeLedger.Api.Middleware;
using StudentFeeLedger.Api.Services;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
public class BranchesController : ControllerBase
{
    private readonly CatalogService _catalog;
    private readonly CollectionService _collections;

    public BranchesController(CatalogService catalog, CollectionService collections)
    {
        _catalog = catalog;
        _collections = collections;
    }

    [HttpPost("/branches")]
    public async Task<ActionResult<BranchDto>> Create([FromBody] CreateBranchRequest request)
    {
        var branch = await _catalog.CreateBranchAsync(request);
        return CreatedAtAction(nameof(GetAll), new { id = branch.Id }, branch);
    }

    [HttpGet("/branches")]
    public async Task<ActionResult<IReadOnlyList<BranchDto>>> GetAll() =>
        Ok(await _catalog.GetBranchesAsync());

    [HttpGet("/branches/{branchId:guid}/collections")]
    public async Task<ActionResult<CollectionReportDto>> GetCollections(
        Guid branchId,
        [FromQuery] string? date)
    {
        var reportDate = ParseDate(date);
        return Ok(await _collections.GetDailyReportAsync(branchId, reportDate));
    }

    [HttpGet("/branches/{branchId:guid}/dues")]
    public async Task<ActionResult<BranchDueReportDto>> GetDues(Guid branchId) =>
        Ok(await _collections.GetBranchDueReportAsync(branchId));

    private static DateOnly ParseDate(string? date)
    {
        if (string.IsNullOrWhiteSpace(date))
            throw ApiException.BadRequest("INVALID_DATE", "A date query parameter in YYYY-MM-DD format is required.");

        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", out var parsed))
            throw ApiException.BadRequest("INVALID_DATE", "Date must be in YYYY-MM-DD format.");

        return parsed;
    }
}
