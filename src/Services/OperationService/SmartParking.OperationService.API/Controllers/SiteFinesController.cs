using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.OperationService.API.Controllers.Base;
using SmartParking.OperationService.Application.Usecase.Fines;

namespace SmartParking.OperationService.API.Controllers;

[Authorize]
[Route("api/v1/sites/{siteId:guid}/sessions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SiteFinesController(IMediator mediator) : ApiControllerBase(mediator)
{
    [HttpPost("{sessionId:guid}/fines")]
    public async Task<IActionResult> IssueFine(
        [FromRoute] Guid siteId,
        [FromRoute] Guid sessionId,
        [FromBody] IssueSessionFineRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new IssueSessionFineCommand(siteId, sessionId, request), ct);
        return StatusCode(StatusCodes.Status201Created, new { success = true, data = result });
    }

    [HttpGet("{sessionId:guid}/fines")]
    public async Task<IActionResult> ListFines(
        [FromRoute] Guid siteId,
        [FromRoute] Guid sessionId,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new ListSessionFinesQuery(siteId, sessionId), ct);
        return Ok(new { success = true, data = result });
    }
}
