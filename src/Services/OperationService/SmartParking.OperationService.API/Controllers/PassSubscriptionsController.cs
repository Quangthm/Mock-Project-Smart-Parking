using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.OperationService.API.Controllers.Base;
using SmartParking.OperationService.Application.Passes;

namespace SmartParking.OperationService.API.Controllers;

[Authorize(Roles = "driver")]
[Route("api/v1/pass-subscriptions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PassSubscriptionsController(IMediator mediator) : ApiControllerBase(mediator)
{
    [HttpGet]
    public async Task<IActionResult> ListOwn(CancellationToken ct)
    {
        var result = await Mediator.Send(new ListOwnPassSubscriptionsQuery(), ct);
        return Ok(new { success = true, data = result });
    }

    [HttpPost]
    public async Task<IActionResult> Prepare(PreparePassPurchaseCommand request, CancellationToken ct)
    {
        var result = await Mediator.Send(request, ct);
        return Ok(new { success = true, data = result });
    }

    [HttpGet("{requestId:guid}")]
    public async Task<IActionResult> GetStatus(Guid requestId, CancellationToken ct)
    {
        var result = await Mediator.Send(new ReadPassSubscriptionStatusQuery(requestId), ct);
        return Ok(new { success = true, data = result });
    }
}
