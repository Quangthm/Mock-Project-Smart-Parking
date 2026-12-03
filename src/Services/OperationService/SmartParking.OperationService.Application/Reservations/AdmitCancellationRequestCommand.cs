using MediatR;

namespace SmartParking.OperationService.Application.Reservations;

public sealed record AdmitCancellationRequestCommand(
    Guid ReservationId,
    Guid IdempotencyKey,
    SubmitCancellationRequest? Request = null) : IRequest<CancellationReceipt>;
