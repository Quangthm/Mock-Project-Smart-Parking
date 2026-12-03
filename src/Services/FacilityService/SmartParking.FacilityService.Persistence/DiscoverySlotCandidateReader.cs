using System.Data;
using Npgsql;
using NpgsqlTypes;
using SmartParking.FacilityService.Application.Discovery;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Persistence;

public sealed class DiscoverySlotCandidateReader(NpgsqlDataSource source) : IDiscoverySlotCandidateReader
{
    // This bounds the whole batch, including incompatible slots examined for scope integrity.
    // The sentinel prevents an oversized universe from becoming a partial successful response.
    private const int MaxRegisteredSlots = 2048;

    public async Task<DiscoveryCandidateBatch> ReadAsync(ReadDiscoverySlotCandidatesQuery query, CancellationToken ct)
    {
        var scan = query.Purpose == "SIMULATED_SCAN";
        var ids = query.Sites.Select(s => s.SiteId).ToArray();
        await using var db = await source.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", db, tx))
            await readOnly.ExecuteNonQueryAsync(ct);
        await using var publications = new NpgsqlCommand("""
            SELECT p.site_id,p.tenant_id,s.tenant_id,p.configuration_version,statement_timestamp()
            FROM facility_discovery_publications p JOIN parking_sites s ON s.id=p.site_id
            JOIN tenants t ON t.id=s.tenant_id
            WHERE p.site_id=ANY(@ids) AND @vehicleType=ANY(p.categories)
              AND s.status='ACTIVE' AND s.deleted_at IS NULL AND t.status='ACTIVE' AND t.deleted_at IS NULL
            """, db, tx);
        publications.Parameters.AddWithValue("ids", ids);
        publications.Parameters.AddWithValue("vehicleType", query.VehicleType);

        var sites = new Dictionary<Guid, DiscoveryCandidateSite>();
        var slots = ids.ToDictionary(id => id, _ => new List<DiscoveryCandidateSlot>());
        DateTimeOffset asOf = default;
        await using (var rows = await publications.ExecuteReaderAsync(ct))
        {
            while (await rows.ReadAsync(ct))
            {
                var id = rows.GetGuid(0);
                var tenant = rows.GetGuid(1);
                if (tenant == Guid.Empty || tenant != rows.GetGuid(2)) throw InvalidScope();
                sites.Add(id, new(id, tenant, rows.GetGuid(3), true, slots[id]));
                asOf = rows.GetFieldValue<DateTimeOffset>(4);
            }
        }
        foreach (var expected in query.Sites)
            if (!sites.TryGetValue(expected.SiteId, out var site) || !scan && site.ConfigurationVersion != expected.ConfigurationVersion)
                throw new StructureException("SEARCH_CHANGED", "Restart the search with the current publication.");

        // Pooled motorcycle capacity (e.g. spatial_unit_capacities MOTORCYCLE > 0) cannot be certified as
        // exhaustive named membership, so completeness must fail closed rather than looking like exact 0.
        if (string.Equals(query.VehicleType, "MOTORCYCLE", StringComparison.Ordinal))
        {
            await using var pools = new NpgsqlCommand("""
                SELECT c.site_id, c.tenant_id,
                       COALESCE(SUM(c.max_capacity), 0)::bigint AS total_pooled,
                       bool_or(c.tenant_id<>u.tenant_id OR c.site_id<>u.site_id) AS wrong_scope
                FROM spatial_unit_capacities c
                JOIN spatial_units u ON u.id=c.spatial_unit_id AND u.deleted_at IS NULL
                WHERE c.site_id=ANY(@ids) AND c.vehicle_type='MOTORCYCLE' AND c.max_capacity > 0
                GROUP BY c.site_id, c.tenant_id
                """, db, tx);
            pools.Parameters.AddWithValue("ids", ids);
            await using var poolRows = await pools.ExecuteReaderAsync(ct);
            while (await poolRows.ReadAsync(ct))
            {
                var site = sites[poolRows.GetGuid(0)];
                if (site.TenantId != poolRows.GetGuid(1) || poolRows.GetBoolean(3)) throw InvalidScope();
                if (poolRows.GetInt64(2) > 0)
                    sites[site.SiteId] = site with { RegisteredMembershipComplete = false };
            }
        }

        await using var candidates = new NpgsqlCommand("""
            SELECT s.site_id,s.tenant_id,s.id,
                   eligibility.exclusive_target,eligibility.category_conflict,
                   eligibility.structural_eligible,eligibility.fixed_backup
            FROM (SELECT * FROM parking_slots WHERE site_id=ANY(@ids) AND deleted_at IS NULL LIMIT @limit) s
            """ + "\n" + SlotEligibilitySql.DiscoveryDecision + "\nORDER BY s.site_id,s.id", db, tx);
        candidates.Parameters.AddWithValue("ids", ids);
        candidates.Parameters.AddWithValue("limit", MaxRegisteredSlots + 1);
        candidates.Parameters.AddWithValue("vehicleType", query.VehicleType);
        candidates.Parameters.AddWithValue("start", scan ? asOf : query.StartAt ?? query.At);
        candidates.Parameters.AddWithValue("end", NpgsqlDbType.TimestampTz, (object?)query.EndAt ?? DBNull.Value);
        var examined = 0;
        await using (var rows = await candidates.ExecuteReaderAsync(ct))
        {
            while (await rows.ReadAsync(ct))
            {
                if (++examined > MaxRegisteredSlots)
                    throw new StructureException("CATALOGUE_UNAVAILABLE", "Candidate batch exceeds the supported read size.");
                var site = sites[rows.GetGuid(0)];
                var slotId = rows.GetGuid(2);
                if (site.TenantId != rows.GetGuid(1) || slotId == Guid.Empty) throw InvalidScope();

                bool? exclusiveTarget = rows.IsDBNull(3) ? null : rows.GetBoolean(3);
                var categoryConflict = rows.GetBoolean(4);
                // Dual-category, cross-scope, or undeclared compatibility breaks exhaustive registered
                // membership completeness for the requested category and is never treated as ordinary stock.
                if (categoryConflict || exclusiveTarget is null)
                {
                    sites[site.SiteId] = site with { RegisteredMembershipComplete = false };
                    continue;
                }

                if (!exclusiveTarget.Value) continue;

                bool? eligible = rows.IsDBNull(5) ? null : rows.GetBoolean(5);
                bool? fixedBackup = rows.IsDBNull(6) ? null : rows.GetBoolean(6);
                slots[site.SiteId].Add(new(slotId, eligible, fixedBackup));
            }
        }
        await tx.CommitAsync(ct);
        return new(asOf, scan ? asOf : query.At, query.StartAt, query.EndAt, ids.Select(id => sites[id]).ToArray());
    }

    private static StructureException InvalidScope() =>
        new("CATALOGUE_UNAVAILABLE", "Candidate scope could not be established.");
}
