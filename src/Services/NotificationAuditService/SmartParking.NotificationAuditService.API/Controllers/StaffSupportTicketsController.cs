using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.NotificationAuditService.API.Common;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Services;
using SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

namespace SmartParking.NotificationAuditService.API.Controllers;

[ApiController]
[Authorize(Policy = "SupportStaff")]
[Route("api/v1/staff/support-tickets")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StaffSupportTicketsController(
    IMediator mediator,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListTickets(
        [FromQuery] string? status,
        [FromQuery] string? category,
        [FromQuery] Guid? siteId,
        CancellationToken ct)
    {
        var result = await mediator.Send(new ListStaffSupportTicketsQuery(status, category, siteId), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetTicket([FromRoute] Guid id, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return UnauthorizedError("Authentication is required.");

        var result = await mediator.Send(new GetSupportTicketDetailQuery(id, currentUser.UserId.Value, IsStaff: true), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        [FromRoute] Guid id,
        [FromBody] UpdateSupportTicketStatusRequestDto request,
        CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return UnauthorizedError("Authentication is required.");

        var result = await mediator.Send(
            new UpdateSupportTicketStatusCommand(id, currentUser.UserId.Value, request.Status, request.ResolutionNotes),
            ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost("{id:guid}/messages")]
    public async Task<IActionResult> AddMessage(
        [FromRoute] Guid id,
        [FromBody] AddSupportTicketMessageRequestDto request,
        CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return UnauthorizedError("Authentication is required.");

        var result = await mediator.Send(
            new AddSupportTicketMessageCommand(
                id,
                currentUser.UserId.Value,
                currentUser.UserRole ?? "STAFF",
                IsStaff: true,
                request.Message),
            ct);
        return Ok(new { success = true, data = result });
    }

    private static IActionResult UnauthorizedError(string message) =>
        new NotificationApiErrorActionResult(NotificationErrorResponse.Error(
            StatusCodes.Status401Unauthorized,
            "UNAUTHORIZED",
            message));
}
