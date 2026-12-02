using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.PaymentService.API.Authentication;
using SmartParking.PaymentService.Application.Usecase.ParkingRevenue;

namespace SmartParking.PaymentService.API.Controllers;

[Authorize(Policy = UserJwtAuthentication.OwnerLotManagementPolicy)]
[ApiController]
[Route("api/v1/payments/owners/lots/{siteId:guid}/parking-revenue-summary")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ParkingRevenueController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        Guid siteId, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, CancellationToken ct)
    {
        var result = await mediator.Send(new GetParkingRevenueQuery(siteId, from, to), ct);
        return Ok(new { success = true, data = result });
    }
}
