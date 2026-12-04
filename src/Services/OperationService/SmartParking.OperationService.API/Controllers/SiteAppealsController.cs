using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.OperationService.API.Controllers.Base;
using SmartParking.OperationService.Application.Usecase.Appeals;

namespace SmartParking.OperationService.API.Controllers;

[Authorize]
[Route("api/v1/sites/{siteId:guid}/appeals")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SiteAppealsController(IMediator mediator) : ApiControllerBase(mediator)
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromRoute] Guid siteId,
        [FromQuery] string? status,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new ListSiteAppealsQuery(siteId, status), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost("{appealId:guid}/review")]
    public async Task<IActionResult> StartReview(
        [FromRoute] Guid siteId,
        [FromRoute] Guid appealId,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new StartAppealReviewCommand(siteId, appealId), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost("{appealId:guid}/escalate")]
    public async Task<IActionResult> Escalate(
        [FromRoute] Guid siteId,
        [FromRoute] Guid appealId,
        [FromBody] EscalateAppealRequest? body,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new EscalateAppealToOwnerCommand(siteId, appealId, body?.Note), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost("{appealId:guid}/decide")]
    public async Task<IActionResult> Decide(
        [FromRoute] Guid siteId,
        [FromRoute] Guid appealId,
        [FromBody] DecideFinancialAppealRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new DecideFinancialAppealCommand(siteId, appealId, request), ct);
        return Ok(new { success = true, data = result });
    }
}
