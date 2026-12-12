using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.Dtos;
using StudentFeeLedger.Api.Services;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
public class ProgramsController : ControllerBase
{
    private readonly CatalogService _catalog;

    public ProgramsController(CatalogService catalog)
    {
        _catalog = catalog;
    }

    [HttpPost("/programs")]
    public async Task<ActionResult<ProgramDto>> Create([FromBody] CreateProgramRequest request)
    {
        var program = await _catalog.CreateProgramAsync(request);
        return CreatedAtAction(nameof(GetAll), new { id = program.Id }, program);
    }

    [HttpGet("/programs")]
    public async Task<ActionResult<IReadOnlyList<ProgramDto>>> GetAll() =>
        Ok(await _catalog.GetProgramsAsync());
}
