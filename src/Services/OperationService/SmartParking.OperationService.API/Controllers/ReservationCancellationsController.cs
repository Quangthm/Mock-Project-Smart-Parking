using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartParking.OperationService.API.Controllers.Base;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.API.Controllers;

[Authorize(Roles = "driver")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReservationCancellationsController(IMediator mediator) : ApiControllerBase(mediator)
{
    [HttpGet("/api/me/reservations/{reservationId:guid}/cancellation-eligibility")]
    public async Task<IActionResult> CheckEligibility(Guid reservationId, CancellationToken ct) =>
        Ok(new { success = true, data = await Mediator.Send(new CheckCancellationEligibilityQuery(reservationId), ct) });

    [HttpPost("/api/me/reservations/{reservationId:guid}/cancel-requests")]
    public async Task<IActionResult> Submit(
        Guid reservationId,
        [FromHeader(Name = "Idempotency-Key")] Guid idempotencyKey,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SubmitCancellationRequest? request = null,
        CancellationToken ct = default)
    {
        var receipt = await Mediator.Send(new AdmitCancellationRequestCommand(reservationId, idempotencyKey, request), ct);
        return AcceptedAtAction(nameof(Read), new { requestId = receipt.CancellationRequestId }, new { success = true, data = receipt });
    }

    [HttpGet("/api/cancellation-requests/{requestId:guid}")]
    public async Task<IActionResult> Read(Guid requestId, CancellationToken ct) =>
        Ok(new { success = true, data = await Mediator.Send(new ReadCancellationReceiptQuery(requestId), ct) });
}
