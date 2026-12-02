using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.FacilityService.Application.Discovery;
using SmartParking.FacilityService.Infrastructure;

namespace SmartParking.FacilityService.API.Controllers;

[ApiController]
[Authorize(Policy = ReservationServiceAuthentication.DiscoveryCandidates)]
public sealed class DiscoverySlotCandidatesController(IMediator mediator) : ControllerBase
{
    public const string RoutePath = "/internal/discovery/v1/slot-candidates:read";

    [HttpPost(RoutePath)]
    [RequestSizeLimit(32 * 1024)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Read(ReadDiscoverySlotCandidatesQuery query, CancellationToken ct)
    {
        var batch = await mediator.Send(query, ct);
        object data = query.Purpose == "SIMULATED_SCAN" ? new
        {
            batch.AsOf, batch.At, batch.StartAt, batch.EndAt,
            Items = batch.Items.Select(site => new
            {
                site.SiteId, site.TenantId, site.ConfigurationVersion, RegisteredMembershipComplete = site.Complete,
                Slots = site.Slots.Select(slot => new { slot.SlotId, slot.Eligible, slot.FixedBackup })
            })
        } : batch;
        return Ok(new { success = true, data, traceId = HttpContext.TraceIdentifier });
    }
}
