using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.PaymentService.API.Authentication;
using SmartParking.PaymentService.Application.DTOs.Refunds;
using SmartParking.PaymentService.Application.Usecase.Refunds;

namespace SmartParking.PaymentService.API.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RefundsController(IMediator mediator) : ControllerBase
{
    [HttpGet("/api/v1/me/refunds/{refundId:guid}")]
    [Authorize(Policy = UserJwtAuthentication.DriverRefundAccessPolicy)]
    public async Task<IActionResult> GetMyRefund([FromRoute] Guid refundId, CancellationToken ct)
    {
        var accountId = AuthenticatedAccountId();
        var result = await mediator.Send(new GetMyRefundQuery(accountId, refundId), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpGet("/api/v1/me/refunds")]
    [Authorize(Policy = UserJwtAuthentication.DriverRefundAccessPolicy)]
    public async Task<IActionResult> ListMyRefunds([FromQuery] Guid? orderId, CancellationToken ct)
    {
        var accountId = AuthenticatedAccountId();
        var result = await mediator.Send(new ListMyRefundsQuery(accountId, orderId), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost("/api/v1/refunds/{refundId:guid}/transition")]
    [Authorize(Policy = UserJwtAuthentication.StaffRefundTransitionPolicy)]
    public async Task<IActionResult> Transition(
        [FromRoute] Guid refundId,
        [FromBody] TransitionRefundRequestDto request,
        CancellationToken ct)
    {
        var actorId = AuthenticatedUserId();
        var role = User.FindFirst("role")?.Value ?? User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        var isOwner = string.Equals(role, "OWNER", StringComparison.OrdinalIgnoreCase)
            || string.Equals(role, "BUSINESS_OWNER", StringComparison.OrdinalIgnoreCase);

        var result = await mediator.Send(
            new TransitionRefundCommand(refundId, actorId, isOwner, request.Status, isOwner),
            ct);
        return Ok(new { success = true, data = result });
    }

    private Guid AuthenticatedAccountId() =>
        Guid.TryParse(User.FindFirst("account_id")?.Value, out var id) ? id : Guid.Empty;

    private Guid AuthenticatedUserId() =>
        Guid.TryParse(User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
            ? id
            : Guid.Empty;
}
