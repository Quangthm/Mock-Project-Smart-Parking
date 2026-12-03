using Npgsql;

namespace SmartParking.FacilityService.Persistence;

internal static class AdditionalSiteApproval
{
    // Both the directory evidence and the final locked publication read use this predicate.
    public static async Task<string?> ReadLotTypeAsync(NpgsqlConnection db, NpgsqlTransaction? tx,
        Guid siteId, Guid tenantId, Guid ownerId, DateTimeOffset reviewedAt, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT replace(s.lot_type, 'multi-storey', 'multi_storey')
            FROM parking_sites s JOIN tenants t ON t.id=s.tenant_id
            JOIN structure_change_audit a ON a.site_id=s.id
            WHERE s.id=$1 AND t.id=$2 AND s.id<>t.id AND s.status='ACTIVE' AND s.deleted_at IS NULL
              AND t.status='ACTIVE' AND t.deleted_at IS NULL AND a.actor_id=$3 AND a.created_at >= $4
              AND a.before_state IS NULL AND a.operation_id IS NULL
              AND a.after_state @> '{"developmentAdditionalSite":true}'::jsonb
              AND a.after_state #>> '{Site,Id}'=s.id::text AND a.after_state #>> '{Site,TenantId}'=t.id::text
              AND EXISTS (SELECT 1 FROM owner_onboarding_provisions o WHERE o.application_id=t.id AND o.site_id=t.id)
              AND NOT EXISTS (SELECT 1 FROM owner_onboarding_provisions o WHERE o.site_id=s.id)
            """, db, tx);
        command.Parameters.AddWithValue(siteId);
        command.Parameters.AddWithValue(tenantId);
        command.Parameters.AddWithValue(ownerId);
        command.Parameters.AddWithValue(reviewedAt.ToUniversalTime());
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct) || reader.IsDBNull(0)) return null;
        var type = reader.GetString(0);
        return type is ("outdoor" or "multi_storey" or "basement") && !await reader.ReadAsync(ct) ? type : null;
    }
}
