using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.DTOs;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class ParkingSessionRepository(ReservationDbContext db)
    : GenericRepository<ParkingSessionRow>(db), IParkingSessionRepository
{
    public async Task<bool> HasUncertainScanEvidenceAsync(Guid tenantId, Guid siteId, DateTimeOffset at, CancellationToken ct)
    {
        if (await db.StructureSiteStates.AnyAsync(s => s.SiteId == siteId && (s.TenantId != tenantId || !s.Active), ct) ||
            await db.StructureEditHolds.AnyAsync(h => h.SiteId == siteId, ct)) return true;

        return await Set.AnyAsync(s => s.SiteId == siteId && s.ExitTime == null &&
            (s.TenantId != tenantId || s.Id == Guid.Empty || s.EntryTime > at ||
             s.SessionStatus != "ACTIVE" && s.SessionStatus != "PENDING_PAYMENT" &&
                 s.SessionStatus != "OVERSTAYED" && s.SessionStatus != "DISPUTED" ||
             s.CurrentSlotId == Guid.Empty || s.CurrentSpatialUnitId == Guid.Empty ||
             s.LocationScannedAt < s.EntryTime || s.LocationScannedAt > at ||
             s.CurrentSlotId == null && (s.CurrentSpatialUnitId != null || s.LocationScannedAt != null)), ct) ||
            await db.SlotAllocations.AnyAsync(a => a.SiteId == siteId && a.AllocationStatus == "OCCUPIED" &&
                a.AllocatedStartTime <= at && at < a.AllocatedEndTime &&
                !Set.Any(s => s.ExitTime == null && s.Id == a.ParkingSessionId && s.TenantId == a.TenantId &&
                    s.SiteId == a.SiteId && s.CurrentSlotId == a.SlotId && s.ReservationId == a.ReservationId), ct);
    }

    public Task<bool> HasLiveSlotAsync(Guid slotId, CancellationToken ct) =>
        Set.AnyAsync(s => s.ExitTime == null && s.CurrentSlotId == slotId, ct);

    public Task<ParkingSessionRow?> FindByIdAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        db.ParkingSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);

    public async Task<IReadOnlyList<ParkingSessionRow>> ListByAccountAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        await db.ParkingSessions.AsNoTracking()
            .Where(s => s.AccountId == accountId)
            .OrderByDescending(s => s.EntryTime)
            .ToListAsync(cancellationToken);

    public async Task<ParkingSessionRow?> FindForUpdateAsync(
        Guid tenantId, Guid siteId, Guid sessionId, CancellationToken cancellationToken)
    {
        var row = await Set.SingleOrDefaultAsync(
            session => session.Id == sessionId &&
                session.TenantId == tenantId &&
                session.SiteId == siteId,
            cancellationToken);
        if (row is not null) await db.Entry(row).ReloadAsync(cancellationToken);
        return row;
    }
    public async Task<IReadOnlyList<ParkingSessionHistoryEntry>> ListSessionsAsync(
        Guid tenantId, Guid siteId, CancellationToken ct)
    {
        var sessions = await db.ParkingSessions.AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.SiteId == siteId)
            .OrderByDescending(s => s.EntryTime).ThenByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
        return sessions.Select(s => new ParkingSessionHistoryEntry(
                s.Id, s.ReservationId, s.TenantId, s.SiteId, s.AccessItemId, s.AccountId,
                s.CurrentSlotId, null, s.OriginalPlate, s.NormalizedPlate, s.VehicleType, s.TicketReference,
                s.EntryTime, s.EntryImageUrl, s.ExitTime, s.ExitImageUrl, s.SessionStatus, s.Version, s.CreatedAt, s.LocationScannedAt, s.CurrentSpatialUnitId)).ToArray();
    }

    public async Task<WalkInParkingSession?> FindActiveWalkInAsync(
        Guid tenantId, Guid siteId, string plate, CancellationToken ct)
    {
        var normalizedPlate = GateRules.NormalizePlate(plate);
        var session = await db.ParkingSessions.AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.SiteId == siteId && s.ReservationId == null &&
                (s.SessionStatus == "ACTIVE" || s.SessionStatus == "PENDING_PAYMENT") && s.NormalizedPlate == normalizedPlate)
            .OrderByDescending(s => s.EntryTime)
            .FirstOrDefaultAsync(ct);
        if (session is null)
            return null;
        return new(session.Id, session.SiteId, session.CurrentSlotId, session.CurrentSlotId?.ToString(),
            session.OriginalPlate ?? session.NormalizedPlate ?? "", session.VehicleType,
            session.EntryTime, session.ExitTime, session.EntryImageUrl, session.ExitImageUrl);
    }

    public Task<bool> HasActivePlateAsync(Guid tenantId, Guid siteId, string plate, CancellationToken ct) =>
        // Identity exclusion is global, including unregistered guests. Never disclose the other site.
        Set.AnyAsync(s => s.NormalizedPlate == plate && s.ExitTime == null, ct);
    public async Task<ParkingSessionRow?> FindByReservationAsync(Guid tenantId, Guid siteId, Guid reservationId, bool active, CancellationToken ct)
    {
        var row = await Set.Where(s => s.TenantId == tenantId && s.SiteId == siteId && s.ReservationId == reservationId &&
            (active ? s.ExitTime == null : s.ExitTime != null)).OrderByDescending(s => s.CreatedAt).FirstOrDefaultAsync(ct);
        if (row is not null) await db.Entry(row).ReloadAsync(ct);
        return row;
    }
}
