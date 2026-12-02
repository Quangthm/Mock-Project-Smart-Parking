using Npgsql;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Persistence;

public sealed class OperatorGateSlotRepository(ParkingDbContext context) : IOperatorGateSlotRepository
{
    public async Task<OperatorGateSlot> ClaimAvailableAsync(
        Guid tenantId,
        Guid siteId,
        string vehicleType,
        Guid? preferredSlotId,
        Guid? targetUnitId,
        bool allowReservedSlot,
        CancellationToken ct)
    {
        var (db, tx) = OwningTransaction();
        await PhysicalSiteGuard.RequireAvailableAsync(db, tx, siteId, ct);
        await using var command = new NpgsqlCommand("""
            WITH candidate AS (
                SELECT id
                FROM parking_slots
                WHERE tenant_id = $1 AND site_id = $2 AND deleted_at IS NULL
                  AND physical_state = 'AVAILABLE'
                  AND (reservation_state IS NULL OR ($6 AND reservation_state = 'RESERVED'))
                  AND ($3 = 'ANY'
                       OR EXISTS (
                           SELECT 1 FROM slot_compatibilities compatibility
                           WHERE compatibility.slot_id = parking_slots.id AND compatibility.vehicle_type = $3
                       )
                       OR (supported_vehicle_type = $3
                           AND NOT EXISTS (
                               SELECT 1 FROM slot_compatibilities compatibility
                               WHERE compatibility.slot_id = parking_slots.id
                           )))
                  AND ($4::uuid IS NULL OR id = $4)
                  AND EXISTS (
                      SELECT 1
                      FROM parking_sites site
                      JOIN tenants tenant ON tenant.id = site.tenant_id
                      WHERE site.id = parking_slots.site_id
                        AND site.tenant_id = parking_slots.tenant_id
                        AND site.status = 'ACTIVE' AND site.deleted_at IS NULL
                        AND tenant.status = 'ACTIVE' AND tenant.deleted_at IS NULL
                  )
                  -- Walk-in entry is physical and immediate, so slots covered right now by an
                  -- active maintenance closure or emergency restriction must not be handed to a
                  -- vehicle. Ancestry, target-unit scope, and half-open [start, end) temporal bounds
                  -- match SlotEligibilitySql so gate admission stays in parity without physical state
                  -- overwrites.
                  AND EXISTS (
                      WITH RECURSIVE ancestors AS (
                          SELECT u.id, u.parent_id, u.site_id, u.tenant_id, u.deleted_at
                          FROM spatial_units u
                          WHERE u.id = parking_slots.spatial_unit_id
                          UNION ALL
                          SELECT u.id, u.parent_id, u.site_id, u.tenant_id, u.deleted_at
                          FROM spatial_units u
                          JOIN ancestors a ON u.id = a.parent_id
                      ) CYCLE id SET cyclic USING ancestry
                      SELECT 1
                      WHERE EXISTS (SELECT 1 FROM ancestors WHERE parent_id IS NULL)
                        AND NOT EXISTS (
                            SELECT 1 FROM ancestors
                            WHERE cyclic
                               OR deleted_at IS NOT NULL
                               OR site_id <> parking_slots.site_id
                               OR tenant_id <> parking_slots.tenant_id
                        )
                        AND ($5::uuid IS NULL OR EXISTS (SELECT 1 FROM ancestors a WHERE a.id = $5))
                        AND NOT EXISTS (
                            SELECT 1
                            FROM structure_maintenance_windows mw
                            WHERE mw.site_id = parking_slots.site_id
                              AND mw.cancelled_at IS NULL
                              AND mw.service_window @> now()
                              AND (
                                  (mw.unit_id IS NULL AND mw.slot_id IS NULL)
                                  OR mw.slot_id = parking_slots.id
                                  OR (mw.slot_id IS NULL AND mw.unit_id IS NOT NULL AND (
                                      EXISTS (SELECT 1 FROM ancestors a WHERE a.id = mw.unit_id)
                                      OR NOT EXISTS (
                                          SELECT 1 FROM spatial_units mu
                                          WHERE mu.id = mw.unit_id
                                            AND mu.site_id = parking_slots.site_id
                                            AND mu.tenant_id = parking_slots.tenant_id
                                      )
                                  ))
                              )
                        )
                        AND NOT EXISTS (
                            SELECT 1
                            FROM structure_emergency_restrictions restriction
                            WHERE restriction.site_id = parking_slots.site_id
                              AND restriction.released_at IS NULL
                              AND (
                                  (restriction.effective_until IS NOT NULL AND restriction.effective_until <= restriction.effective_from)
                                  OR (restriction.effective_from <= now()
                                      AND (restriction.effective_until IS NULL OR restriction.effective_until > now()))
                              )
                              AND (
                                  restriction.scope = 'SITE'
                                  OR restriction.slot_id = parking_slots.id
                                  OR (restriction.scope = 'SLOT' AND restriction.slot_id IS NULL)
                                  OR (restriction.scope = 'UNIT' AND restriction.slot_id IS NULL AND (
                                      (restriction.unit_id IS NOT NULL AND EXISTS (SELECT 1 FROM ancestors a WHERE a.id = restriction.unit_id))
                                      OR restriction.unit_id IS NULL
                                      OR NOT EXISTS (
                                          SELECT 1 FROM spatial_units ru
                                          WHERE ru.id = restriction.unit_id
                                            AND ru.site_id = parking_slots.site_id
                                            AND ru.tenant_id = parking_slots.tenant_id
                                      )
                                  ))
                                  OR restriction.scope NOT IN ('SITE', 'UNIT', 'SLOT')
                              )
                        )
                  )
                ORDER BY slot_code
                LIMIT 1
                FOR UPDATE SKIP LOCKED
            )
            UPDATE parking_slots slot
            SET physical_state = 'OCCUPIED', reservation_state = NULL,
                updated_at = now()
            FROM candidate
            WHERE slot.id = candidate.id
            RETURNING slot.id, slot.slot_code, slot.supported_vehicle_type
            """, db, tx);
        command.Parameters.AddWithValue(tenantId);
        command.Parameters.AddWithValue(siteId);
        command.Parameters.AddWithValue(vehicleType);
        command.Parameters.AddWithValue((object?)preferredSlotId ?? DBNull.Value);
        command.Parameters.AddWithValue((object?)targetUnitId ?? DBNull.Value);
        command.Parameters.AddWithValue(allowReservedSlot);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            throw new StructureException("NO_AVAILABLE_SLOT", "No eligible parking slot is available for a walk-in vehicle.");
        var slot = new OperatorGateSlot(reader.GetGuid(0), reader.GetString(1),
            reader.IsDBNull(2) ? string.Empty : reader.GetString(2));
        await reader.CloseAsync();
        return slot;
    }

    public async Task<bool> ReleaseAsync(Guid tenantId, Guid siteId, Guid slotId, CancellationToken ct)
    {
        var (db, tx) = OwningTransaction();
        await PhysicalSiteGuard.RequireAvailableAsync(db, tx, siteId, ct);
        await using var command = new NpgsqlCommand("""
            UPDATE parking_slots
            SET physical_state = 'AVAILABLE', updated_at = now()
            WHERE tenant_id = $1 AND site_id = $2 AND id = $3
              AND physical_state = 'OCCUPIED'
            """, db, tx);
        command.Parameters.AddWithValue(tenantId);
        command.Parameters.AddWithValue(siteId);
        command.Parameters.AddWithValue(slotId);
        return await command.ExecuteNonQueryAsync(ct) > 0;
    }

    private (NpgsqlConnection, NpgsqlTransaction) OwningTransaction()
    {
        var transaction = context.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Gate changes require the owning UoW transaction.");
        return ((NpgsqlConnection)context.Database.GetDbConnection(),
            (NpgsqlTransaction)transaction.GetDbTransaction());
    }
}
