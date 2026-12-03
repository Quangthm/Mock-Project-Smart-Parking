using MediatR;

namespace SmartParking.OperationService.Application.Reservations;

public sealed record ProcessCancellationSignal(Guid RequestId, object Signal) : IRequest<string>;
