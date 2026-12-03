using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Common.Interfaces.Persistence;

public interface IConflictLookupRepository
{
    Task<ReservationRow?> FindReservationByIdAsync(Guid tenantId, Guid siteId, Guid reservationId, CancellationToken ct);
    Task<ParkingSessionRow?> FindSessionByIdAsync(Guid tenantId, Guid siteId, Guid sessionId, CancellationToken ct);
    Task<IReadOnlyList<ReservationRow>> ListSiteReservationsAsync(Guid tenantId, Guid siteId, CancellationToken ct);
    Task<IReadOnlyList<ParkingSessionRow>> ListActiveSiteSessionsAsync(Guid tenantId, Guid siteId, CancellationToken ct);
    Task<IReadOnlyList<SlotAllocationRow>> ListActiveSiteAllocationsAsync(Guid tenantId, Guid siteId, CancellationToken ct);
    Task<IReadOnlyList<SlotAllocationRow>> ListAllocationsForReservationAsync(Guid tenantId, Guid siteId, Guid reservationId, CancellationToken ct);
    Task AddCancellationEvidenceAsync(ReservationCancellationEvidence evidence, CancellationToken ct);
}
