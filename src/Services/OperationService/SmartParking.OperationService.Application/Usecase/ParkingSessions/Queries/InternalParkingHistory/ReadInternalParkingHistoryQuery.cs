using MediatR;

namespace SmartParking.OperationService.Application.Usecase.ParkingSessions.Queries.InternalParkingHistory;

public sealed record ReadInternalParkingHistoryQuery(InternalParkingHistoryRequest Request)
    : IRequest<IReadOnlyList<InternalParkingHistorySession>>;
