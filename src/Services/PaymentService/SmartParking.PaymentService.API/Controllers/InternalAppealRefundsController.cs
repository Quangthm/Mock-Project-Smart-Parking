using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.PaymentService.API.Authentication;
using SmartParking.PaymentService.Application.DTOs.Refunds;
using SmartParking.PaymentService.Application.Usecase.Refunds;

namespace SmartParking.PaymentService.API.Controllers;

[ApiController]
[AllowAnonymous]
[InternalOperationsAuthorize]
[Route("internal")]
public sealed class InternalAppealRefundsController(IMediator mediator) : ControllerBase
{
    [HttpPost("appeal-refunds")]
    public async Task<IActionResult> CreateAppealRefund(
        [FromBody] CreateAppealRefundRequestDto request,
        CancellationToken ct)
    {
        var result = await mediator.Send(new CreateAppealRefundCommand(request), ct);
        if (result.IsReplayed)
        {
            Response.Headers.TryAdd("Idempotency-Replayed", "true");
            return Ok(new { success = true, data = result });
        }

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result });
    }

    [HttpGet("payments/accounts/{accountId:guid}/eligible-settled-orders")]
    public async Task<IActionResult> GetEligibleSettledOrders(
        [FromRoute] Guid accountId,
        CancellationToken ct)
    {
        var result = await mediator.Send(new GetEligibleSettledOrdersForAppealQuery(accountId), ct);
        return Ok(new { success = true, data = result });
    }
}
