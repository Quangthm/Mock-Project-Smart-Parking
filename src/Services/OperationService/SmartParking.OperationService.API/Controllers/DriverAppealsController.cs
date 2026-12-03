using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.OperationService.API.Controllers.Base;
using SmartParking.OperationService.Application.Usecase.Appeals;

namespace SmartParking.OperationService.API.Controllers;

[Authorize(Roles = "driver")]
[Route("api/v1/me/appeals")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DriverAppealsController(IMediator mediator) : ApiControllerBase(mediator)
{
    [HttpGet("eligible-targets")]
    public async Task<IActionResult> EligibleTargets(CancellationToken ct)
    {
        var result = await Mediator.Send(new GetDriverEligibleAppealTargetsQuery(), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var result = await Mediator.Send(new ListDriverAppealsQuery(), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpGet("{appealId:guid}")]
    public async Task<IActionResult> GetById([FromRoute] Guid appealId, CancellationToken ct)
    {
        var result = await Mediator.Send(new GetDriverAppealDetailQuery(appealId), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost]
    public async Task<IActionResult> Submit(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] SubmitFinancialAppealRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new SubmitFinancialAppealCommand(idempotencyKey, request), ct);
        if (result.IsReplayed)
        {
            Response.Headers.TryAdd("Idempotency-Replayed", "true");
            return Ok(new { success = true, data = result });
        }

        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result });
    }
}
