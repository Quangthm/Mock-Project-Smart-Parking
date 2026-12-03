using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.DTOs.ParkingRevenue;

namespace SmartParking.PaymentService.Application.Usecase.ParkingRevenue;

public sealed class GetParkingRevenueQueryHandler(
    IOwnerSiteAccessPort siteAccess,
    IParkingRevenueRepository revenue) : IRequestHandler<GetParkingRevenueQuery, ParkingRevenueSummary>
{
    public async Task<ParkingRevenueSummary> Handle(GetParkingRevenueQuery query, CancellationToken ct)
    {
        var scope = await siteAccess.ValidateOwnerSiteAsync(query.SiteId, ct);
        var categories = await revenue.GetAsync(
            scope.TenantId, query.SiteId, query.From?.ToUniversalTime(), query.To?.ToUniversalTime(), ct);
        return new ParkingRevenueSummary(query.SiteId, "VND", categories);
    }
}
