namespace SmartParking.PaymentService.Application.DTOs.ParkingRevenue;

public sealed record ParkingRevenueSummary(Guid SiteId, string Currency, IReadOnlyList<ParkingRevenueCategory> Categories);
