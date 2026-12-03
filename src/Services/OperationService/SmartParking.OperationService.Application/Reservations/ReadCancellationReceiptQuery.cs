using MediatR;

namespace SmartParking.OperationService.Application.Reservations;

public sealed record ReadCancellationReceiptQuery(Guid RequestId) : IRequest<CancellationStatusView>;
