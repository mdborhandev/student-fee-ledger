using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.Dtos;
using StudentFeeLedger.Api.Services;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
public class CoursesController : ControllerBase
{
    private readonly CatalogService _catalog;

    public CoursesController(CatalogService catalog)
    {
        _catalog = catalog;
    }

    [HttpPatch("/courses/{courseId:guid}")]
    public async Task<ActionResult<CourseDto>> UpdateFee(Guid courseId, [FromBody] UpdateCourseFeeRequest request) =>
        Ok(await _catalog.UpdateCourseFeeAsync(courseId, request));
}
