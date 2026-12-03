using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.NotificationAuditService.API.Common;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Services;
using SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

namespace SmartParking.NotificationAuditService.API.Controllers;

[ApiController]
[Authorize(Roles = "DRIVER,driver,CUSTOMER")]
[Route("api/v1/support-tickets")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SupportTicketsController(
    IMediator mediator,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListMyTickets([FromQuery] string? status, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return UnauthorizedError("Authentication is required.");

        var result = await mediator.Send(new ListMySupportTicketsQuery(currentUser.UserId.Value, status), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetMyTicket([FromRoute] Guid id, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return UnauthorizedError("Authentication is required.");

        var result = await mediator.Send(new GetSupportTicketDetailQuery(id, currentUser.UserId.Value, IsStaff: false), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost]
    public async Task<IActionResult> CreateTicket(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] CreateSupportTicketRequestDto request,
        CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return UnauthorizedError("Authentication is required.");

        var result = await mediator.Send(
            new CreateSupportTicketCommand(
                currentUser.UserId.Value,
                currentUser.UserRole ?? "DRIVER",
                idempotencyKey,
                request),
            ct);

        if (result.IsReplayed)
        {
            Response.Headers.TryAdd("Idempotency-Replayed", "true");
            return Ok(new { success = true, data = result });
        }

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result });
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
                currentUser.UserRole ?? "DRIVER",
                IsStaff: false,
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
