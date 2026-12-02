using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Persistence.Repositories;

// Each lateral read uses the same paired scope and site-specific effective stay.
// One extra row distinguishes exact completeness from an incomplete family.
internal sealed class DiscoveryFactBatchQuery(ReservationDbContext db, IReadOnlyList<DiscoveryCapacityScope> scopes,
    DateTimeOffset point, DateTimeOffset[] ends)
{
    internal const int SentinelCount = ReservationAvailability.AdvisoryFactLimit + 1;

    private static string ApplicableAllocation(string alias) => $"""
        {alias}.allocation_status IN ('RESERVED','OCCUPIED') AND {alias}.allocated_end_time > @point
        AND ({alias}.allocated_start_time <= @point OR {alias}.allocated_start_time < scope.until_at)
        """;

    private static readonly string AllocationOwner = $"""
        EXISTS (SELECT 1 FROM slot_allocations a
            WHERE a.tenant_id = scope.tenant AND a.site_id = scope.site AND a.reservation_id = f.id
            AND {ApplicableAllocation("a")})
        """;

    private IQueryable<T> Rows<T>(string table, string predicate, params NpgsqlParameter[] extra) where T : class
    {
        var sql = $"""
            SELECT facts.* FROM unnest(@tenants, @sites, @ends) AS scope(tenant, site, until_at)
            CROSS JOIN LATERAL (
                SELECT f.* FROM {table} f WHERE f.tenant_id = scope.tenant AND f.site_id = scope.site
                AND ({predicate})
                LIMIT @limit
            ) facts
            """;
        object[] args = [new NpgsqlParameter("tenants", scopes.Select(s => s.TenantId).ToArray()),
            new NpgsqlParameter("sites", scopes.Select(s => s.SiteId).ToArray()),
            new NpgsqlParameter("ends", ends), new NpgsqlParameter("point", point.ToUniversalTime()),
            new NpgsqlParameter("limit", SentinelCount), .. extra];
        return db.Set<T>().FromSqlRaw(sql, args).AsNoTracking();
    }

    internal IQueryable<ParkingSessionRow> Sessions() =>
        Rows<ParkingSessionRow>("parking_sessions", "f.exit_time IS NULL")
            .Select(v => new ParkingSessionRow { Id = v.Id, TenantId = v.TenantId, SiteId = v.SiteId,
                ReservationId = v.ReservationId, EntryTime = v.EntryTime, CurrentSlotId = v.CurrentSlotId,
                VehicleType = v.VehicleType, SessionStatus = v.SessionStatus, LocationScannedAt = v.LocationScannedAt });

    internal IQueryable<SlotAllocationRow> Allocations() =>
        Rows<SlotAllocationRow>("slot_allocations", ApplicableAllocation("f"));

    internal IQueryable<ReservationRow> Bookings(DateTimeOffset evaluated, Guid[] admissionOwnerSites) =>
        Rows<ReservationRow>("reservations", $"""
            (f.status IN ('CONFIRMED','ALLOCATED','PARKING','PENDING_PAYMENT') AND {AllocationOwner})
            OR (scope.site = ANY(@admission_owner_sites) AND EXISTS (SELECT 1 FROM parking_sessions v
                    WHERE v.tenant_id = scope.tenant AND v.site_id = scope.site AND v.reservation_id = f.id
                    AND v.exit_time IS NULL AND v.vehicle_type = 'CAR' AND v.current_slot_id IS NULL)
                AND (f.status IN ('CONFIRMED','ALLOCATED','PARKING','PENDING_PAYMENT')
                    OR f.status = 'CANCELLED' AND f.active_claim_slot_id IS NULL AND NOT {AllocationOwner}))
            OR (f.status IN ('CONFIRMED','ALLOCATED','PARKING','PENDING_PAYMENT') AND
                    coalesce(f.claim_end_time, f.expected_end_time) > @point AND (
                        (f.status = 'PENDING_PAYMENT' AND
                            (f.hold_expires_at IS NULL OR f.hold_expires_at > @evaluated OR
                             f.hold_expires_at <= f.created_at OR f.hold_expires_at > f.expected_start_time))
                        OR (f.status <> 'PENDING_PAYMENT' AND (
                            f.expected_start_time <= @point OR f.expected_start_time < scope.until_at OR
                            CASE WHEN NOT isfinite(f.expected_start_time) THEN true
                            WHEN jsonb_typeof(f.accepted_operational_policy_snapshot
                                #> ARRAY['Values','RESERVATION_PROTECTION_WINDOW']) = 'number'
                                AND (f.accepted_operational_policy_snapshot #>> ARRAY['Values','RESERVATION_PROTECTION_WINDOW'])
                                    ~ '^[0-9]+$' AND length(f.accepted_operational_policy_snapshot #>> ARRAY['Values','RESERVATION_PROTECTION_WINDOW']) <= 10
                            THEN CASE WHEN (f.accepted_operational_policy_snapshot
                                #>> ARRAY['Values','RESERVATION_PROTECTION_WINDOW'])::bigint <= 2147483647
                                THEN extract(epoch FROM (f.expected_start_time - @point)) <= 60::bigint *
                                  (f.accepted_operational_policy_snapshot #>> ARRAY['Values','RESERVATION_PROTECTION_WINDOW'])::bigint
                                ELSE true END
                            ELSE true END
                        ))
                    )
            )
            """, new("admission_owner_sites", admissionOwnerSites), new("evaluated", evaluated))
            .Select(r => new ReservationRow { Id = r.Id, TenantId = r.TenantId, SiteId = r.SiteId,
                VehicleType = r.VehicleType, TargetSlotId = r.TargetSlotId, ActiveClaimSlotId = r.ActiveClaimSlotId,
                ExpectedStartTime = r.ExpectedStartTime, ExpectedEndTime = r.ClaimEndTime ?? r.ExpectedEndTime,
                Status = r.Status, HoldExpiresAt = r.HoldExpiresAt, CreatedAt = r.CreatedAt,
                AcceptedOperationalPolicySnapshot = r.AcceptedOperationalPolicySnapshot });

    internal IQueryable<ReservationQuotaConfig> Quotas(string category) =>
        Rows<ReservationQuotaConfig>("reservation_quota_configs", "f.is_active AND f.vehicle_type = @category",
            new NpgsqlParameter("category", category));
}
