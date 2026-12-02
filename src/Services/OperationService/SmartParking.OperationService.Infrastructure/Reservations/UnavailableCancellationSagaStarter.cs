using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Infrastructure.Reservations;

public sealed class UnavailableCancellationSagaStarter : ICancellationSagaStarter
{
    public Task StartAsync(Guid cancellationRequestId, DateTimeOffset deadline, CancellationToken ct) =>
        throw new ReservationGateException(503, "RESERVATION_ADMISSION_DISABLED", "Reservation cancellation workflow is unavailable.");
}
