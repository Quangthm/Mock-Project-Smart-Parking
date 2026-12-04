using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;

namespace SmartParking.OperationService.Application.Reservations;

public sealed class CheckCancellationDeadlineHandler(
    IReservationCancellationRequestRepository requests,
    IReservationBookingRepository bookings,
    IUnitOfWork work,
    ICancellationMessages? messages = null) : IRequestHandler<CheckCancellationDeadline, ReservationDeadlineResult>
{
    public async Task<ReservationDeadlineResult> Handle(CheckCancellationDeadline command, CancellationToken ct)
    {
        await using var transaction = await work.BeginTransactionAsync(ct);
        var request = await requests.LockAsync(command.RequestId, ct);
        if (request is null || request.OverallDeadline != command.ExpectedAt ||
            request.State is not ("CHECKING" or "FINALIZING"))
            return ReservationDeadlineResult.Obsolete;

        var now = await bookings.DatabaseNowAsync(ct);
        if (now < command.ExpectedAt)
            return ReservationDeadlineResult.Early(command.ExpectedAt - now);

        request.Expire(now);
        await (messages ?? throw new InvalidOperationException("Cancellation deadline messaging unavailable."))
            .WakeAsync(request.Id, request.OverallDeadline, ct);
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ReservationDeadlineResult.Completed;
    }
}
