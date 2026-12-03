using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;

namespace SmartParking.OperationService.Application.Usecase.ParkingSessions.Queries.InternalParkingHistory;

public sealed class ReadInternalParkingHistoryQueryHandler(IParkingSessionRepository repository)
    : IRequestHandler<ReadInternalParkingHistoryQuery, IReadOnlyList<InternalParkingHistorySession>>
{
    public Task<IReadOnlyList<InternalParkingHistorySession>> Handle(
        ReadInternalParkingHistoryQuery query,
        CancellationToken ct)
    {
        var request = query.Request;
        if (request.AccountId == Guid.Empty)
            throw new ArgumentException("AccountId is required.", nameof(request));
        if (request.Status is not ("ALL" or "ACTIVE" or "COMPLETED" or "PARKING" or "PENDING_PAYMENT"))
            throw new ArgumentException("Unsupported status.", nameof(request));
        if (request.Vehicles.Count > 100)
            throw new ArgumentException("Too many registration periods.", nameof(request));
        return repository.ListInternalHistoryAsync(
            request.AccountId,
            request.Status,
            request.Vehicles,
            ct);
    }
}
