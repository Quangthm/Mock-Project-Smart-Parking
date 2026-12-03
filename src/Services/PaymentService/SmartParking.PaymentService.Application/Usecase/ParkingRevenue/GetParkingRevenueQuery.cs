using MediatR;
using SmartParking.PaymentService.Application.DTOs.ParkingRevenue;

namespace SmartParking.PaymentService.Application.Usecase.ParkingRevenue;

public sealed record GetParkingRevenueQuery(Guid SiteId, DateTimeOffset? From, DateTimeOffset? To)
    : IRequest<ParkingRevenueSummary>;
