namespace SmartParking.OperationService.Application.Reservations;

public sealed record CancellationReceipt(
    Guid CancellationRequestId,
    Guid ReservationId,
    string State,
    string? OutcomeCode,
    int PollAfterSeconds);
