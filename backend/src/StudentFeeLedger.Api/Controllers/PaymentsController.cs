using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.Dtos;
using StudentFeeLedger.Api.Services;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
public class PaymentsController : ControllerBase
{
    private readonly PaymentService _payments;

    public PaymentsController(PaymentService payments)
    {
        _payments = payments;
    }

    [HttpPost("/payments/{paymentId:guid}/reversal")]
    public async Task<ActionResult<PaymentDto>> Reverse(Guid paymentId, [FromBody] ReversePaymentRequest request) =>
        Ok(await _payments.ReverseAsync(paymentId, request));
}
