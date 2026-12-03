using MediatR;

namespace SmartParking.PaymentService.Application.Reservations;

public sealed record ReadReservationRefundStatusQuery(Guid AccountId, Guid ReservationId)
    : IRequest<ReservationRefundStatusView>;
