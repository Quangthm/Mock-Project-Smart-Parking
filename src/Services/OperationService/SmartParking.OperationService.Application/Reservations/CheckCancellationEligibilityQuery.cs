using MediatR;

namespace SmartParking.OperationService.Application.Reservations;

public sealed record CheckCancellationEligibilityQuery(Guid ReservationId) : IRequest<CancellationEligibilityView>;
