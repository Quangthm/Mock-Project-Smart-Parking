using SmartParking.OperationService.Application.DTOs;
using SmartParking.OperationService.Application.Usecase.ParkingSessions.Queries.InternalParkingHistory;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Common.Interfaces.Persistence;

public interface IParkingSessionRepository : IRepository<ParkingSessionRow>
{
    Task<bool> HasUncertainScanEvidenceAsync(Guid tenantId, Guid siteId, DateTimeOffset at, CancellationToken ct);
    Task<bool> HasLiveSlotAsync(Guid slotId, CancellationToken ct);

    Task<ParkingSessionRow?> FindByIdAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ParkingSessionRow>> ListByAccountAsync(Guid accountId, CancellationToken cancellationToken = default);
    Task<ParkingSessionRow?> FindForUpdateAsync(Guid tenantId, Guid siteId, Guid sessionId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ParkingSessionHistoryEntry>> ListSessionsAsync(Guid tenantId, Guid siteId, CancellationToken ct);
    Task<WalkInParkingSession?> FindActiveWalkInAsync(Guid tenantId, Guid siteId, string plate, CancellationToken ct);
    Task<bool> HasActivePlateAsync(Guid tenantId, Guid siteId, string plate, CancellationToken ct);
    Task<ParkingSessionRow?> FindByReservationAsync(Guid tenantId, Guid siteId, Guid reservationId, bool active, CancellationToken ct);
    Task<IReadOnlyList<InternalParkingHistorySession>> ListInternalHistoryAsync(
        Guid accountId,
        string? statusFilter,
        IReadOnlyList<InternalRegistrationPeriod> periods,
        CancellationToken ct);
}
