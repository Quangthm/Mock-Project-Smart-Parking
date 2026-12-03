using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.NotificationAuditService.API.Common;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Services;
using SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

namespace SmartParking.NotificationAuditService.API.Controllers;

[ApiController]
[Authorize(Roles = "DRIVER,driver,CUSTOMER")]
[Route("api/v1/reported-issues")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReportedIssuesController(
    IMediator mediator,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListMine(CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return UnauthorizedError("Authentication is required.");

        var result = await mediator.Send(new ListMyReportedIssuesQuery(currentUser.UserId.Value), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateReportedIssueRequest request,
        CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return UnauthorizedError("Authentication is required.");

        var result = await mediator.Send(
            new CreateReportedIssueCommand(currentUser.UserId.Value, request),
            ct);
        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> HideMine([FromRoute] Guid id, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return UnauthorizedError("Authentication is required.");

        var result = await mediator.Send(
            new DeleteMyReportedIssueCommand(id, currentUser.UserId.Value),
            ct);
        return Ok(new { success = true, data = result });
    }

    private static IActionResult UnauthorizedError(string message) =>
        new NotificationApiErrorActionResult(NotificationErrorResponse.Error(
            StatusCodes.Status401Unauthorized,
            "UNAUTHORIZED",
            message));
}
