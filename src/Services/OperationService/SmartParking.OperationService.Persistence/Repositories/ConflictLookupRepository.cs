using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class ConflictLookupRepository(ReservationDbContext db) : IConflictLookupRepository
{
    public Task<ReservationRow?> FindReservationByIdAsync(Guid tenantId, Guid siteId, Guid reservationId, CancellationToken ct) =>
        db.Reservations.SingleOrDefaultAsync(
            r => r.Id == reservationId && r.TenantId == tenantId && r.SiteId == siteId, ct);

    public Task<ParkingSessionRow?> FindSessionByIdAsync(Guid tenantId, Guid siteId, Guid sessionId, CancellationToken ct) =>
        db.ParkingSessions.SingleOrDefaultAsync(
            s => s.Id == sessionId && s.TenantId == tenantId && s.SiteId == siteId, ct);

    public async Task<IReadOnlyList<ReservationRow>> ListSiteReservationsAsync(Guid tenantId, Guid siteId, CancellationToken ct) =>
        await db.Reservations.AsNoTracking()
            .Where(r => r.TenantId == tenantId && r.SiteId == siteId &&
                        (r.Status == "CONFIRMED" || r.Status == "ALLOCATED" || r.Status == "PENDING_PAYMENT" || r.Status == "PARKING"))
            .OrderBy(r => r.ExpectedStartTime)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ParkingSessionRow>> ListActiveSiteSessionsAsync(Guid tenantId, Guid siteId, CancellationToken ct) =>
        await db.ParkingSessions.AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.SiteId == siteId && s.ExitTime == null)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SlotAllocationRow>> ListActiveSiteAllocationsAsync(Guid tenantId, Guid siteId, CancellationToken ct) =>
        await db.SlotAllocations.AsNoTracking()
            .Where(a => a.TenantId == tenantId && a.SiteId == siteId &&
                        (a.AllocationStatus == "RESERVED" || a.AllocationStatus == "OCCUPIED"))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SlotAllocationRow>> ListAllocationsForReservationAsync(
        Guid tenantId, Guid siteId, Guid reservationId, CancellationToken ct) =>
        await db.SlotAllocations
            .Where(a => a.TenantId == tenantId && a.SiteId == siteId && a.ReservationId == reservationId)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(ct);

    public async Task AddCancellationEvidenceAsync(ReservationCancellationEvidence evidence, CancellationToken ct) =>
        await db.Set<ReservationCancellationEvidence>().AddAsync(evidence, ct);
}
