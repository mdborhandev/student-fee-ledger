using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.Dtos;
using StudentFeeLedger.Api.Services;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
public class StudentsController : ControllerBase
{
    private readonly StudentService _students;
    private readonly PaymentService _payments;

    public StudentsController(StudentService students, PaymentService payments)
    {
        _students = students;
        _payments = payments;
    }

    [HttpPost("/students")]
    public async Task<ActionResult<StudentDetailDto>> Enroll([FromBody] EnrollStudentRequest request)
    {
        var student = await _students.EnrollAsync(request);
        return CreatedAtAction(nameof(GetById), new { studentId = student.Id }, student);
    }

    [HttpGet("/students")]
    public async Task<ActionResult<IReadOnlyList<StudentListItemDto>>> GetAll([FromQuery] string? search) =>
        Ok(await _students.ListAsync(search));

    [HttpGet("/students/{studentId:guid}")]
    public async Task<ActionResult<StudentDetailDto>> GetById(Guid studentId) =>
        Ok(await _students.GetDetailAsync(studentId));

    [HttpPost("/students/{studentId:guid}/payments")]
    public async Task<ActionResult<PaymentDto>> ReceivePayment(Guid studentId, [FromBody] ReceivePaymentRequest request)
    {
        var payment = await _payments.ReceiveAsync(studentId, request);
        return Ok(payment);
    }
}
