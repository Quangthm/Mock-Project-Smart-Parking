using MediatR;

namespace SmartParking.OperationService.Application.Reservations;

public sealed record CheckCancellationDeadline(Guid RequestId, DateTimeOffset ExpectedAt) : IRequest<ReservationDeadlineResult>;
