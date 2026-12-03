using SmartParking.PaymentService.Application.DTOs.ParkingRevenue;

namespace SmartParking.PaymentService.Application.Common.Interfaces.Persistence;

public interface IParkingRevenueRepository
{
    Task<IReadOnlyList<ParkingRevenueCategory>> GetAsync(
        Guid tenantId, Guid siteId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct);
}
