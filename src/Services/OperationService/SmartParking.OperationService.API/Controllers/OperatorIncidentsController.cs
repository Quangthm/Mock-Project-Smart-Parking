using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.OperationService.API.Controllers.Base;
using SmartParking.OperationService.Application.Incidents.Commands;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Application.Incidents.Queries;

namespace SmartParking.OperationService.API.Controllers;

[Authorize(Roles = "operator")]
[Route("api/v1/sites/{siteId:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OperatorIncidentsController(IMediator mediator) : ApiControllerBase(mediator)
{
    [HttpPost("incidents")]
    public async Task<IActionResult> ReportIncident(
        [FromRoute] Guid siteId,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        ReportOperationalIncidentRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new ReportOperationalIncidentCommand(siteId, idempotencyKey, request), ct);
        if (result.IsReplayed)
        {
            Response.Headers.TryAdd("Idempotency-Replayed", "true");
            return Ok(new { success = true, data = result });
        }

        return Created($"/api/v1/sites/{siteId:D}/incidents/{result.Id:D}", new { success = true, data = result });
    }

    [HttpGet("incidents")]
    public async Task<IActionResult> ListIncidents(
        [FromRoute] Guid siteId,
        [FromQuery] string? status = null,
        [FromQuery] string? incidentType = null,
        [FromQuery] bool? hasEvidence = null,
        CancellationToken ct = default)
    {
        var result = await Mediator.Send(
            new ListOperationalIncidentsQuery(siteId, status, incidentType, hasEvidence), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpGet("incidents/{incidentId:guid}")]
    public async Task<IActionResult> GetIncidentDetail(
        [FromRoute] Guid siteId,
        [FromRoute] Guid incidentId,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new GetOperationalIncidentDetailQuery(siteId, incidentId), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPatch("incidents/{incidentId:guid}/transition")]
    public async Task<IActionResult> TransitionIncident(
        [FromRoute] Guid siteId,
        [FromRoute] Guid incidentId,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        TransitionOperationalIncidentRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(
            new TransitionOperationalIncidentCommand(siteId, incidentId, idempotencyKey, request), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost("violations")]
    public async Task<IActionResult> ReportViolation(
        [FromRoute] Guid siteId,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        ReportSuspectedViolationRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new ReportSuspectedViolationCommand(siteId, idempotencyKey, request), ct);
        if (result.IsReplayed)
        {
            Response.Headers.TryAdd("Idempotency-Replayed", "true");
            return Ok(new { success = true, data = result });
        }

        return Created($"/api/v1/sites/{siteId:D}/violations/{result.Id:D}", new { success = true, data = result });
    }

    [HttpGet("violations")]
    public async Task<IActionResult> ListViolations(
        [FromRoute] Guid siteId,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
    {
        var result = await Mediator.Send(new ListViolationFindingsQuery(siteId, status), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpGet("violations/{violationId:guid}")]
    public async Task<IActionResult> GetViolationDetail(
        [FromRoute] Guid siteId,
        [FromRoute] Guid violationId,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new GetViolationFindingDetailQuery(siteId, violationId), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPatch("violations/{violationId:guid}/review")]
    public async Task<IActionResult> ReviewViolation(
        [FromRoute] Guid siteId,
        [FromRoute] Guid violationId,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        ReviewViolationFindingRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(
            new ReviewViolationFindingCommand(siteId, violationId, idempotencyKey, request), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost("slot-overrides")]
    public async Task<IActionResult> ExecuteSlotOverride(
        [FromRoute] Guid siteId,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        ExecuteManualSlotOverrideRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new ExecuteManualSlotOverrideCommand(siteId, idempotencyKey, request), ct);
        if (result.IsReplayed)
        {
            Response.Headers.TryAdd("Idempotency-Replayed", "true");
        }

        return Ok(new { success = true, data = result });
    }

    [HttpGet("reservation-conflicts")]
    public async Task<IActionResult> ListReservationConflicts(
        [FromRoute] Guid siteId,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new ListReservationConflictsQuery(siteId), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost("reservations/{reservationId:guid}/conflict-recovery")]
    public async Task<IActionResult> RecoverReservationConflict(
        [FromRoute] Guid siteId,
        [FromRoute] Guid reservationId,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        RecoverReservationConflictRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(
            new RecoverReservationConflictCommand(siteId, reservationId, idempotencyKey, request), ct);
        if (result.IsReplayed)
        {
            Response.Headers.TryAdd("Idempotency-Replayed", "true");
        }

        return Ok(new { success = true, data = result });
    }
}
