using System.Data;
using System.Text.Json;
using Npgsql;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Availability;
using SmartParking.FacilityService.Application.Common.Helpers;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Persistence;

// Read-only projection. Never takes the site advisory lock or writes synchronization rows.
public sealed class PostgresOperationalLayoutReader(NpgsqlDataSource source, IStructureCommitments commitments) : IOperationalLayoutReader
{
    private static NpgsqlCommand Command(NpgsqlConnection db, NpgsqlTransaction tx, string sql, params object?[] values)
    {
        var command = new NpgsqlCommand(sql, db, tx);
        foreach (var value in values) command.Parameters.Add(new NpgsqlParameter { Value = value ?? DBNull.Value });
        return command;
    }

    private sealed record UnitRow(Guid Id, Guid? ParentId, UnitType Type, string Name, int MaxCapacity);
    private sealed record SlotRow(
        Guid Id, Guid UnitId, string Code, string? VehicleType, string? SlotType,
        string? PhysicalState, string? ReservationState, string? Coordinates3D, string? Features,
        DateTimeOffset UpdatedAt);
    private sealed record ProjectedSlot(Guid UnitId, SlotVisualStateDto Dto);

    public async Task<OperationalLayoutReadResult> ReadAsync(
        LayoutReadScope scope, Guid siteId, VehicleType? vehicleType, string? floor, CancellationToken ct)
    {
        await using var db = await source.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);

        Guid siteKey; Guid siteTenantId; string siteCode; string siteName; string siteStatus;
        string? lotType; string? modelFileName; DateTimeOffset structuralObservedAt;
        await using (var cmd = Command(db, tx, """
            SELECT s.id, s.tenant_id, s.site_code, s.name, s.status, s.lot_type, s.model_file_name, statement_timestamp()
            FROM parking_sites s
            JOIN tenants t ON t.id = s.tenant_id
            WHERE s.id = $1
              AND s.deleted_at IS NULL
              AND ($2::uuid[] IS NULL OR s.tenant_id = ANY($2))
              AND ($3::boolean OR s.status = 'ACTIVE')
              AND t.status = 'ACTIVE'
              AND t.deleted_at IS NULL
            """, siteId, scope.TenantIds?.ToArray(), scope.IncludeInactiveSites))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            if (!await r.ReadAsync(ct))
                throw new StructureException("SITE_NOT_FOUND", "Parking site was not found in this tenant.");
            siteKey = r.GetGuid(0);
            siteTenantId = r.GetGuid(1);
            siteCode = r.GetString(2);
            siteName = r.GetString(3);
            siteStatus = r.GetString(4);
            lotType = r.IsDBNull(5) ? null : r.GetString(5);
            modelFileName = r.IsDBNull(6) ? null : r.GetString(6);
            structuralObservedAt = AsUtc(r.GetFieldValue<DateTimeOffset>(7).UtcDateTime);
        }

        Guid? configurationVersion = null;
        await using (var cmd = Command(db, tx, "SELECT to_regclass('facility_discovery_publications') IS NOT NULL"))
        {
            var hasPublicationsTable = (bool)(await cmd.ExecuteScalarAsync(ct))!;
            if (hasPublicationsTable)
            {
                await using var cfgCmd = Command(db, tx, """
                    SELECT configuration_version
                    FROM facility_discovery_publications
                    WHERE site_id=$1 AND tenant_id=$2
                    """, siteId, siteTenantId);
                var scalar = await cfgCmd.ExecuteScalarAsync(ct);
                if (scalar is Guid cfg)
                    configurationVersion = cfg;
            }
        }

        var units = new List<UnitRow>();
        await using (var cmd = Command(db, tx,
            "SELECT id, parent_id, unit_type, name, max_capacity FROM spatial_units WHERE site_id=$1 AND tenant_id=$2 AND deleted_at IS NULL",
            siteId, siteTenantId))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct))
                units.Add(new UnitRow(
                    r.GetGuid(0),
                    r.IsDBNull(1) ? null : r.GetGuid(1),
                    Enum.TryParse<UnitType>(r.GetString(2), out var type) ? type : UnitType.FLOOR,
                    r.GetString(3),
                    r.GetInt32(4)));
        var unitById = units.ToDictionary(unit => unit.Id);

        var rows = new List<SlotRow>();
        // jsonb is read as its text representation and parsed in C# so the projection
        // emits JSON objects/values rather than JSON strings.
        await using (var cmd = Command(db, tx, """
            SELECT id, spatial_unit_id, slot_code, supported_vehicle_type, slot_type,
                   physical_state, reservation_state, coordinates_3d, features, updated_at
            FROM parking_slots
            WHERE site_id=$1 AND tenant_id=$2 AND deleted_at IS NULL
            ORDER BY slot_code
            """, siteId, siteTenantId))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct))
                rows.Add(new SlotRow(
                    r.GetGuid(0), r.GetGuid(1), r.GetString(2),
                    r.IsDBNull(3) ? null : r.GetString(3),
                    r.IsDBNull(4) ? null : r.GetString(4),
                    r.IsDBNull(5) ? null : r.GetString(5),
                    r.IsDBNull(6) ? null : r.GetString(6),
                    r.IsDBNull(7) ? null : r.GetString(7),
                    r.IsDBNull(8) ? null : r.GetString(8),
                    AsUtc(r.GetDateTime(9))));

        int motorcycleMaxCapacity; int motorcycleCapacityRows;
        await using (var cmd = Command(db, tx, """
            SELECT COALESCE(SUM(c.max_capacity), 0)::int, COUNT(*)::int
            FROM spatial_unit_capacities c
            JOIN spatial_units u ON u.id = c.spatial_unit_id AND u.deleted_at IS NULL
            WHERE c.site_id=$1 AND c.tenant_id=$2 AND c.vehicle_type='MOTORCYCLE'
            """, siteId, siteTenantId))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            await r.ReadAsync(ct);
            motorcycleMaxCapacity = r.GetInt32(0);
            motorcycleCapacityRows = r.GetInt32(1);
        }

        // Live maintenance windows for this site, read in the same RepeatableRead snapshot.
        var windows = new List<MaintenanceWindow>();
        await using (var cmd = Command(db, tx, """
            SELECT id, tenant_id, site_id, unit_id, slot_id, lower(service_window), upper(service_window),
                   reason, created_by, created_at, cancelled_at, enforcement_state, enforcement_ref, acknowledged_at
            FROM structure_maintenance_windows
            WHERE site_id=$1 AND tenant_id=$2 AND cancelled_at IS NULL
            ORDER BY lower(service_window)
            """, siteId, siteTenantId))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct))
                windows.Add(new MaintenanceWindow(
                    r.GetGuid(0), r.GetGuid(1), r.GetGuid(2),
                    r.IsDBNull(3) ? null : r.GetGuid(3),
                    r.IsDBNull(4) ? null : r.GetGuid(4),
                    AsUtc(r.GetDateTime(5)).UtcDateTime,
                    AsUtc(r.GetDateTime(6)).UtcDateTime,
                    r.GetString(7),
                    r.GetGuid(8),
                    AsUtc(r.GetDateTime(9)).UtcDateTime,
                    r.IsDBNull(10) ? null : AsUtc(r.GetDateTime(10)).UtcDateTime,
                    r.GetString(11),
                    r.IsDBNull(12) ? null : r.GetGuid(12),
                    r.IsDBNull(13) ? null : AsUtc(r.GetDateTime(13)).UtcDateTime));

        var compatibilitiesBySlot = new Dictionary<Guid, HashSet<string>>();
        await using (var cmd = Command(db, tx, """
            SELECT slot_id, vehicle_type
            FROM slot_compatibilities
            WHERE site_id=$1 AND tenant_id=$2
            """, siteId, siteTenantId))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            while (await r.ReadAsync(ct))
            {
                var slotId = r.GetGuid(0);
                var compatType = r.GetString(1);
                if (!compatibilitiesBySlot.TryGetValue(slotId, out var set))
                {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    compatibilitiesBySlot[slotId] = set;
                }
                set.Add(compatType);
            }
        }

        // Live emergency restrictions in the same RepeatableRead snapshot. They hide capacity
        // immediately, regardless of whether Operations reconciliation has completed.
        var restrictions = new List<EmergencyRestriction>();
        await using (var cmd = Command(db, tx, """
            SELECT id, tenant_id, site_id, mode, scope, unit_id, slot_id, affected_slot_ids,
                   reason, effective_from, effective_until, created_by, created_at, released_at, released_by
            FROM structure_emergency_restrictions
            WHERE site_id=$1 AND tenant_id=$2 AND released_at IS NULL
              AND (effective_until IS NULL OR effective_until > now())
            ORDER BY created_at
            """, siteId, siteTenantId))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct))
                restrictions.Add(new EmergencyRestriction(
                    r.GetGuid(0), r.GetGuid(1), r.GetGuid(2),
                    r.GetString(3), r.GetString(4),
                    r.IsDBNull(5) ? null : r.GetGuid(5),
                    r.IsDBNull(6) ? null : r.GetGuid(6),
                    JsonSerializer.Deserialize<List<Guid>>(r.GetString(7)) ?? [],
                    r.GetString(8),
                    AsUtc(r.GetDateTime(9)),
                    r.IsDBNull(10) ? null : AsUtc(r.GetDateTime(10)),
                    r.GetGuid(11),
                    AsUtc(r.GetDateTime(12)),
                    r.IsDBNull(13) ? null : AsUtc(r.GetDateTime(13)),
                    r.IsDBNull(14) ? null : r.GetGuid(14)));

        await tx.CommitAsync(ct);
        await db.CloseAsync();

        var snapshot = await commitments.ReadSnapshotAsync(siteTenantId, siteId, ct);
        var occupiedSlots = snapshot.OccupiedSlots?.ToHashSet()
            ?? throw new StructureException("DEPENDENCY_UNAVAILABLE", "Operations occupation is unavailable.");

        // Zero windows keeps ServiceAvailability null so the v1.2.0 wire shape is untouched.
        var overlay = windows.Count == 0
            ? null
            : new OperationalMaintenanceOverlay(
                windows,
                siteStatus,
                DateTime.UtcNow,
                unitById.ToDictionary(pair => pair.Key, pair => pair.Value.ParentId));

        var restrictionOverlay = restrictions.Count == 0
            ? null
            : new OperationalRestrictionOverlay(
                restrictions,
                DateTime.UtcNow,
                unitById.ToDictionary(pair => pair.Key, pair => pair.Value.ParentId));

        var floors = units
            .Where(unit => unit.Type == UnitType.FLOOR)
            // OPEN (D0-5): no floor level column exists; level is the 1-based name-ascending ordinal.
            .OrderBy(unit => unit.Name, StringComparer.Ordinal)
            .Select((unit, index) => new FloorProjectionDto(unit.Id, unit.Name, unit.Name, index + 1, unit.MaxCapacity))
            .ToArray();

        var projected = rows
            .Select(row =>
            {
                var dto = Project(row, unitById, occupiedSlots.Contains(row.Id));
                var maintained = overlay?.Apply(dto, row.UnitId) ?? dto;
                return new ProjectedSlot(row.UnitId, restrictionOverlay?.Apply(maintained, row.UnitId) ?? maintained);
            })
            .ToArray();

        // Post-mask counts are computed over the full unfiltered row set. The filtered slots[]
        // is only a display subset, so computing these after filtering would leak BACKUP counts
        // and would change metrics based on query parameters.
        var maskedReserved = projected
            .Where(slot => slot.Dto.ReservationState is ReservationState.RESERVED or ReservationState.BACKUP)
            .ToArray();
        var maskedReservedCount = maskedReserved.Length;
        var maskedZoneReservedCounts = maskedReserved
            .Where(slot => slot.Dto.ZoneCode is not null)
            .GroupBy(slot => slot.Dto.ZoneCode!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        var totalPhysicalCapacity = projected.Count(slot => slot.Dto.SupportedVehicleType == VehicleType.CAR);
        var occupiedCount = projected.Count(slot => slot.Dto.PhysicalState == PhysicalState.OCCUPIED);
        var reservedCount = projected.Count(slot => slot.Dto.ReservationState == ReservationState.RESERVED);
        var availableCarSlots = projected.Count(slot =>
            slot.Dto.SupportedVehicleType == VehicleType.CAR &&
            slot.Dto.PhysicalState == PhysicalState.AVAILABLE &&
            slot.Dto.ReservationState == ReservationState.UNRESERVED);
        // Rule 15: if no MOTORCYCLE capacity row exists, emit 0/0/0 instead of throwing.
        var motorcycleOccupied = motorcycleCapacityRows == 0
            ? 0
            : projected.Count(slot =>
                slot.Dto.SupportedVehicleType == VehicleType.MOTORCYCLE &&
                slot.Dto.PhysicalState == PhysicalState.OCCUPIED);

        var zoneCapacities = units
            .Where(unit => unit.Type == UnitType.ZONE)
            .OrderBy(unit => unit.Name, StringComparer.Ordinal)
            .Select(zone =>
            {
                var inZone = projected.Where(slot => IsInSubtree(unitById, slot.UnitId, zone.Id)).ToArray();
                var occupied = inZone.Count(slot => slot.Dto.PhysicalState == PhysicalState.OCCUPIED);
                // OPEN (D0-5): approximated by subtree RESERVED count — no zone-level allocation source.
                var reserved = inZone.Count(slot => slot.Dto.ReservationState == ReservationState.RESERVED);
                var floorUnit = Ancestor(unitById, zone.Id, UnitType.FLOOR);
                return new ZoneCapacityDto(
                    zone.Id, zone.Name, floorUnit?.Name ?? string.Empty, zone.Name,
                    zone.MaxCapacity, occupied,
                    // OPEN (D0-5): approximated by subtree RESERVED count — no zone-level allocation source.
                    reserved, reserved);
            })
            .ToArray();

        IEnumerable<SlotVisualStateDto> filtered = projected.Select(slot => slot.Dto);
        if (vehicleType is { } requestedVehicle)
            filtered = filtered.Where(slot => slot.SupportedVehicleType == requestedVehicle);
        if (!string.IsNullOrWhiteSpace(floor))
        {
            if (!floors.Any(item => string.Equals(item.FloorCode, floor, StringComparison.OrdinalIgnoreCase)))
                throw new StructureException("INVALID_FLOOR", "Unknown floor code.");
            filtered = filtered.Where(slot => string.Equals(slot.FloorCode, floor, StringComparison.OrdinalIgnoreCase));
        }

        var filteredSlots = filtered.ToArray();
        var structuralSnapshot = BuildStructuralSnapshot(
            siteTenantId,
            siteKey,
            configurationVersion,
            modelFileName,
            lotType,
            structuralObservedAt,
            siteStatus,
            rows,
            projected,
            filteredSlots,
            compatibilitiesBySlot,
            overlay,
            restrictionOverlay);

        return new OperationalLayoutReadResult(
            new OperationalLayoutProjectionDto(
                siteKey,
                siteCode,
                siteName,
                OperationalLayoutContract.Version,
                DateTimeOffset.UtcNow,
                // OPEN (R3): prototype until a freshness source exists.
                true,
                OperationalLayoutContract.StalenessThresholdSeconds,
                new LayoutMetricsDto(
                    totalPhysicalCapacity,
                    occupiedCount,
                    reservedCount,
                    availableCarSlots,
                    new MotorcycleCapacityDto(
                        motorcycleMaxCapacity,
                        motorcycleOccupied,
                        Math.Max(0, motorcycleMaxCapacity - motorcycleOccupied)),
                    zoneCapacities),
                floors,
                filteredSlots,
                ServiceAvailability: overlay?.ServiceAvailability,
                StructuralSnapshot: structuralSnapshot),
            maskedReservedCount,
            maskedZoneReservedCounts);
    }

    private static OperationalLayoutStructuralSnapshot BuildStructuralSnapshot(
        Guid tenantId,
        Guid siteId,
        Guid? configurationVersion,
        string? modelFileName,
        string? lotType,
        DateTimeOffset structuralObservedAt,
        string siteStatus,
        IReadOnlyList<SlotRow> rawRows,
        IReadOnlyList<ProjectedSlot> projected,
        IReadOnlyList<SlotVisualStateDto> filteredSlots,
        IReadOnlyDictionary<Guid, HashSet<string>> compatibilitiesBySlot,
        OperationalMaintenanceOverlay? overlay,
        OperationalRestrictionOverlay? restrictionOverlay)
    {
        var rowById = rawRows.ToDictionary(static row => row.Id);
        var visibleSlotIds = filteredSlots.Select(static slot => slot.SlotId).ToHashSet();
        var facts = new OperationalLayoutStructuralSlotFact[projected.Count];

        for (var i = 0; i < projected.Count; i++)
        {
            var item = projected[i];
            var slot = item.Dto;
            var raw = rowById[slot.SlotId];
            var isBlocked = (overlay?.IsBlocked(slot.SlotId, item.UnitId) ?? false) ||
                (restrictionOverlay?.IsBlocked(slot.SlotId, item.UnitId) ?? false);
            compatibilitiesBySlot.TryGetValue(slot.SlotId, out var compatibleTypes);

            facts[i] = new OperationalLayoutStructuralSlotFact(
                slot.SlotId,
                slot.SlotCode,
                raw.Coordinates3D,
                raw.VehicleType,
                slot.PhysicalState,
                slot.ReservationState,
                isBlocked,
                visibleSlotIds.Contains(slot.SlotId),
                compatibleTypes);
        }

        return OperationalLayoutStructuralSnapshotBuilder.Build(
            tenantId,
            siteId,
            configurationVersion,
            modelFileName,
            lotType,
            structuralObservedAt,
            siteStatus,
            facts);
    }

    private static SlotVisualStateDto Project(SlotRow row, IReadOnlyDictionary<Guid, UnitRow> units, bool occupied)
    {
        var physicalState = occupied ? PhysicalState.OCCUPIED : row.PhysicalState is "AVAILABLE" or "OCCUPIED"
            ? PhysicalState.AVAILABLE : OperationalStateMapping.MapPhysicalState(row.PhysicalState);
        var reservationState = OperationalStateMapping.MapReservationState(row.ReservationState);
        var slotType = Enum.TryParse<SlotType>(row.SlotType, out var parsedType) && Enum.IsDefined(parsedType)
            ? parsedType
            : SlotType.STANDARD;
        // OPEN: supported_vehicle_type is nullable in the schema and the contract has no
        // UNKNOWN member. OVERSIZED keeps a missing/unknown type out of car capacity.
        var vehicleType = Enum.TryParse<VehicleType>(row.VehicleType, out var parsedVehicle) && Enum.IsDefined(parsedVehicle)
            ? parsedVehicle
            : VehicleType.OVERSIZED;

        var floor = Ancestor(units, row.UnitId, UnitType.FLOOR);
        var zone = Ancestor(units, row.UnitId, UnitType.ZONE);
        // OPEN: no row column exists; nearest BLOCK ancestor name is the documented approximation.
        var block = Ancestor(units, row.UnitId, UnitType.BLOCK);

        return new SlotVisualStateDto(
            row.Id,
            row.Code,
            floor?.Id ?? Guid.Empty,
            floor?.Name ?? string.Empty,
            zone?.Name,
            block?.Name,
            vehicleType,
            slotType,
            physicalState,
            reservationState,
            // No session_type column exists in FacilityService.
            null,
            slotType == SlotType.EV && physicalState == PhysicalState.OCCUPIED,
            physicalState == PhysicalState.AVAILABLE && reservationState == ReservationState.UNRESERVED,
            ParseJson(row.Coordinates3D),
            ParseJson(row.Features),
            // No session/plate source in FacilityService for Phase 1a.
            null,
            row.UpdatedAt);
    }

    private static JsonElement? ParseJson(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try
        {
            using var document = JsonDocument.Parse(value);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static UnitRow? Ancestor(
        IReadOnlyDictionary<Guid, UnitRow> units, Guid unitId, UnitType type)
    {
        var current = unitId;
        for (var depth = 0; depth < 64 && units.TryGetValue(current, out var unit); depth++)
        {
            if (unit.Type == type) return unit;
            if (unit.ParentId is not { } parent) return null;
            current = parent;
        }
        return null;
    }

    private static bool IsInSubtree(
        IReadOnlyDictionary<Guid, UnitRow> units, Guid unitId, Guid ancestorId)
    {
        var current = unitId;
        for (var depth = 0; depth < 64 && units.TryGetValue(current, out var unit); depth++)
        {
            if (unit.Id == ancestorId) return true;
            if (unit.ParentId is not { } parent) return false;
            current = parent;
        }
        return false;
    }

    private static DateTimeOffset AsUtc(DateTime value)
        => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
