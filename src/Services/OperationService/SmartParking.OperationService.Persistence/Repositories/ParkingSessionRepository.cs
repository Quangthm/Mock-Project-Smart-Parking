using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.DTOs;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain;
using SmartParking.OperationService.Application.Usecase.ParkingSessions.Queries.InternalParkingHistory;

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

    public async Task<IReadOnlyList<InternalParkingHistorySession>> ListInternalHistoryAsync(
        Guid accountId,
        string? statusFilter,
        IReadOnlyList<InternalRegistrationPeriod> periods,
        CancellationToken ct)
    {
        var normalizedStatus = string.IsNullOrWhiteSpace(statusFilter) ||
                               string.Equals(statusFilter, "ALL", StringComparison.OrdinalIgnoreCase)
            ? null
            : statusFilter.Trim().ToUpperInvariant();

        IQueryable<ParkingSessionRow> reservationQuery = db.ParkingSessions.AsNoTracking()
            .Where(s => s.ReservationId != null &&
                        (s.AccountId == null || s.AccountId == accountId) &&
                        db.Reservations.Any(r => r.Id == s.ReservationId &&
                                                 r.AccountId == accountId &&
                                                 r.TenantId == s.TenantId &&
                                                 r.SiteId == s.SiteId));

        IQueryable<ParkingSessionRow>? walkInQuery = null;
        foreach (var period in periods)
        {
            if (!TryValidatePeriod(period))
                continue;
            var normalizedPlate = GateRules.NormalizePlate(period.CanonicalPlate);
            var category = period.VehicleType;
            var registered = period.RegisteredAt;
            var removed = period.RemovedAt;
            var candidate = db.ParkingSessions.AsNoTracking()
                .Where(s => s.ReservationId == null &&
                            s.AccountId == null &&
                            s.VehicleType == category &&
                            s.NormalizedPlate == normalizedPlate &&
                            s.EntryTime > registered &&
                            (!removed.HasValue || s.EntryTime < removed.Value));
            walkInQuery = walkInQuery is null ? candidate : walkInQuery.Union(candidate);
        }

        var query = walkInQuery is null
            ? reservationQuery
            : reservationQuery.Union(walkInQuery);

        if (normalizedStatus is not null)
            query = query.Where(s => s.SessionStatus == normalizedStatus);

        var candidates = await query
            .OrderByDescending(s => s.EntryTime)
            .ThenByDescending(s => s.Id)
            .Take(5001)
            .ToArrayAsync(ct);
        if (candidates.Length > 5000)
            throw new InvalidOperationException("PARKING_HISTORY_CANDIDATE_BOUND");

        var eligible = new List<InternalParkingHistorySession>();
        var seen = new HashSet<Guid>();
        foreach (var session in candidates)
        {
            if (!seen.Add(session.Id))
                continue;

            if (session.ReservationId != null)
            {
                eligible.Add(ProjectInternal(session));
                continue;
            }

            if (session.AccountId != null)
                continue;

            var matches = periods.Any(period =>
                TryValidatePeriod(period) &&
                period.VehicleType == session.VehicleType &&
                period.RegisteredAt < session.EntryTime &&
                (!period.RemovedAt.HasValue || session.EntryTime < period.RemovedAt.Value) &&
                MatchHistoricalIdentity(session.OriginalPlate, session.NormalizedPlate,
                    period.CanonicalPlate, period.VehicleType));
            if (matches)
                eligible.Add(ProjectInternal(session));
        }

        return eligible
            .OrderByDescending(s => s.EntryTime)
            .ThenByDescending(s => s.ParkingSessionId)
            .ToArray();
    }

    private static InternalParkingHistorySession ProjectInternal(ParkingSessionRow session) =>
        new(
            session.Id,
            session.SiteId,
            session.OriginalPlate ?? session.NormalizedPlate ?? "",
            session.VehicleType,
            session.ReservationId.HasValue ? "RESERVATION" : "WALK_IN",
            session.ReservationId,
            session.EntryTime,
            session.ExitTime,
            session.SessionStatus);

    private static bool TryValidatePeriod(InternalRegistrationPeriod period)
    {
        if (period.VehicleId == Guid.Empty ||
            period.VehicleType is not ("CAR" or "MOTORCYCLE") ||
            period.RemovedAt.HasValue && period.RemovedAt.Value <= period.RegisteredAt)
            return false;
        return TryNormalizeHistoricalPlate(period.CanonicalPlate, period.VehicleType, out _);
    }

    private static bool MatchHistoricalIdentity(
        string? originalPlate,
        string? normalizedPlate,
        string canonicalPlate,
        string vehicleType)
    {
        if (!TryNormalizeHistoricalPlate(originalPlate, vehicleType, out var originalCanonical))
            return false;
        if (!string.Equals(originalCanonical, canonicalPlate, StringComparison.Ordinal))
            return false;
        if (string.IsNullOrWhiteSpace(normalizedPlate))
            return false;
        return string.Equals(
            GateRules.NormalizePlate(normalizedPlate),
            GateRules.NormalizePlate(canonicalPlate),
            StringComparison.Ordinal);
    }

    private static bool TryNormalizeHistoricalPlate(
        string? raw,
        string vehicleType,
        out string canonical)
    {
        canonical = "";
        if (string.IsNullOrWhiteSpace(raw) || vehicleType is not ("CAR" or "MOTORCYCLE"))
            return false;
        var value = System.Text.RegularExpressions.Regex.Replace(
            raw.Trim().ToUpperInvariant(), @"[\s.\-]", "");
        var pattern = vehicleType == "CAR"
            ? @"^[1-9][0-9][A-Z][0-9]{5}$"
            : @"^[1-9][0-9][A-Z][A-Z0-9][0-9]{5}$";
        if (!System.Text.RegularExpressions.Regex.IsMatch(value, pattern))
            return false;
        canonical = value;
        return true;
    }

}
