using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.NotificationAuditService.API.Common;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Services;
using SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

namespace SmartParking.NotificationAuditService.API.Controllers;

[ApiController]
[Authorize(Policy = "SupportStaff")]
[Route("api/v1/staff/reported-issues")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StaffReportedIssuesController(
    IMediator mediator,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListForSite([FromQuery] Guid siteId, CancellationToken ct)
    {
        var result = await mediator.Send(new ListStaffReportedIssuesQuery(siteId), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPatch("{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(
        [FromRoute] Guid id,
        [FromQuery] Guid siteId,
        CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated ||
            !currentUser.UserId.HasValue ||
            !currentUser.AccountId.HasValue)
        {
            return UnauthorizedError("A verified staff identity is required.");
        }

        var result = await mediator.Send(
            new ResolveReportedIssueCommand(
                id,
                siteId,
                currentUser.UserId.Value,
                currentUser.AccountId.Value),
            ct);
        return Ok(new { success = true, data = result });
    }

    private static IActionResult UnauthorizedError(string message) =>
        new NotificationApiErrorActionResult(NotificationErrorResponse.Error(
            StatusCodes.Status401Unauthorized,
            "UNAUTHORIZED",
            message));
}
