using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using SmartParking.Contracts.Facility;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Common.Helpers;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.Common.Interfaces.Services;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Persistence;

internal sealed class ParkingStructureEdit(
    FacilityOutboxTransaction txScope,
    OwnerScope owner,
    Guid siteId,
    Guid? operationId,
    ParkingStructure structure,
    ILayoutInvalidationPublisher? layoutInvalidations,
    IFacilityStructurePublisher? structurePublisher = null,
    IFacilityMaintenancePublisher? maintenancePublisher = null,
    IFacilityCapacityRestrictionPublisher? restrictionPublisher = null,
    TimeProvider? clock = null) : IParkingStructureEdit
{
    private readonly NpgsqlConnection db = txScope.Connection;
    private readonly NpgsqlTransaction tx = txScope.Transaction;
    private readonly TimeProvider timeProvider = clock ?? TimeProvider.System;
    private readonly HashSet<Guid> liveUnitsAtLoad = structure.Units.Select(unit => unit.Id).ToHashSet();
    private readonly HashSet<Guid> liveSlotsAtLoad = structure.Slots.Select(slot => slot.Id).ToHashSet();
    private readonly Dictionary<Guid, ParkingSlot> liveSlotsByIdAtLoad = structure.Slots.ToDictionary(slot => slot.Id);
    private readonly HashSet<Guid> releasedSlotsAtLoad = structure.ReleasedSlots.Select(slot => slot.Id).ToHashSet();
    private readonly HashSet<Guid> livePathsAtLoad = structure.Paths.Select(path => path.Id).ToHashSet();
    // A restored row already exists in the database, so it must take the UPDATE path and never be
    // INSERTed. The released rows are part of the "existing" set for exactly that reason.
    private readonly HashSet<Guid> existingUnits = structure.Units.Select(unit => unit.Id)
        .Union(structure.ReleasedUnits.Select(unit => unit.Id)).ToHashSet();
    private readonly HashSet<Guid> existingSlots = structure.Slots.Select(slot => slot.Id)
        .Union(structure.ReleasedSlots.Select(slot => slot.Id)).ToHashSet();
    private readonly HashSet<Guid> existingPaths = structure.Paths.Select(path => path.Id)
        .Union(structure.ReleasedPaths.Select(path => path.Id)).ToHashSet();
    private readonly string before = PostgresParkingStructureRepository.AuditState(structure);
    public ParkingStructure Structure => structure;

    public async Task CommitAsync(
        Guid? markedSlot,
        string? reason,
        CancellationToken ct)
    {
        try
        {
            var site = structure.Site;
            var configVersionBefore = await ReadConfigurationVersionAsync(site.TenantId, site.Id, ct);

            await PostgresParkingStructureRepository.Execute(db, tx, """
                UPDATE parking_sites SET site_code=$2, name=$3, address=$4, latitude=$5::numeric, longitude=$6::numeric,
                status=$7, total_physical_capacity=$8, updated_at=CURRENT_TIMESTAMP WHERE id=$1
                """, ct, site.Id, site.Code, site.Name, site.Address, site.Latitude, site.Longitude, site.Status, structure.Slots.Count);
            // Children are soft-deleted before their parents. No historical reference is cascaded away.
            // Only rows that were live at load can become soft-deleted; released rows keep their original timestamp.
            foreach (var id in livePathsAtLoad.Except(structure.Paths.Select(p => p.Id)))
                await PostgresParkingStructureRepository.Execute(db, tx, "UPDATE parking_access_paths SET deleted_at=CURRENT_TIMESTAMP WHERE id=$1", ct, id);
            foreach (var id in liveSlotsAtLoad.Except(structure.Slots.Select(s => s.Id)))
                await PostgresParkingStructureRepository.Execute(db, tx, "UPDATE parking_slots SET deleted_at=CURRENT_TIMESTAMP WHERE id=$1", ct, id);
            foreach (var id in liveUnitsAtLoad.Except(structure.Units.Select(u => u.Id)))
                await PostgresParkingStructureRepository.Execute(db, tx, "UPDATE spatial_units SET deleted_at=CURRENT_TIMESTAMP WHERE id=$1", ct, id);
            foreach (var u in structure.Units.OrderBy(u => u.Path.Length))
            {
                if (existingUnits.Contains(u.Id))
                    await PostgresParkingStructureRepository.Execute(db, tx, "UPDATE spatial_units SET name=$2, max_capacity=$3, deleted_at=NULL, updated_at=CURRENT_TIMESTAMP WHERE id=$1", ct, u.Id, u.Name, u.MaxCapacity);
                else
                {
                    if (await ReleasedUnitAsync(u, ct) is { } released) throw released;
                    await PostgresParkingStructureRepository.Execute(db, tx, """
                        INSERT INTO spatial_units(id,tenant_id,site_id,parent_id,path,unit_type,name,max_capacity)
                        VALUES ($1,$2,$3,$4::uuid,$5,$6,$7,$8)
                        """, ct, u.Id, site.TenantId, site.Id, u.ParentId, u.Path, u.Type.ToString(), u.Name, u.MaxCapacity);
                }
            }
            foreach (var s in structure.Slots)
            {
                if (existingSlots.Contains(s.Id))
                {
                    await PostgresParkingStructureRepository.Execute(db, tx, """
                        UPDATE parking_slots SET spatial_unit_id=$2, slot_code=$3, supported_vehicle_type=$4, slot_type=$5,
                        coordinates_3d=$6::jsonb, features=$7::jsonb, reservation_state=$8, deleted_at=NULL,
                        updated_at=CURRENT_TIMESTAMP WHERE id=$1
                        """, ct, s.Id, s.UnitId, s.Code, s.VehicleType.ToString(), s.Type.ToString(), s.Coordinates3D, s.Features, s.ReservationState);
                    // Resurrection returns the slot to service. Deletion only allowed a non-occupied row,
                    // so the stored physical state is cleared instead of resurrecting a stale overlay.
                    if (!liveSlotsAtLoad.Contains(s.Id))
                        await PostgresParkingStructureRepository.Execute(db, tx, "UPDATE parking_slots SET physical_state='AVAILABLE', reservation_state=NULL, deleted_at=NULL, updated_at=CURRENT_TIMESTAMP WHERE id=$1", ct, s.Id);
                }
                else
                {
                    if (await ReleasedSlotAsync(s, ct) is { } released) throw released;
                    await PostgresParkingStructureRepository.Execute(db, tx, """
                        INSERT INTO parking_slots(id,tenant_id,site_id,spatial_unit_id,slot_code,supported_vehicle_type,slot_type,coordinates_3d,features)
                        VALUES ($1,$2,$3,$4,$5,$6,$7,$8::jsonb,$9::jsonb)
                        """, ct, s.Id, site.TenantId, site.Id, s.UnitId, s.Code, s.VehicleType.ToString(), s.Type.ToString(), s.Coordinates3D, s.Features);
                }
            }
            // Compatibility is the source of truth and lives in the same transaction as the slot row.
            // Surplus rows are deleted so the table matches the declared set exactly.
            foreach (var s in structure.Slots)
            {
                await PostgresParkingStructureRepository.Execute(db, tx, "DELETE FROM slot_compatibilities WHERE slot_id=$1", ct, s.Id);
                IReadOnlyList<VehicleType> compatibility = s.VehicleTypes.Count > 0 ? s.VehicleTypes : [s.VehicleType];
                foreach (var vehicleType in compatibility.Distinct())
                    await PostgresParkingStructureRepository.Execute(db, tx, """
                        INSERT INTO slot_compatibilities(tenant_id,site_id,slot_id,vehicle_type)
                        VALUES ($1,$2,$3,$4)
                        """, ct, site.TenantId, site.Id, s.Id, vehicleType.ToString());
            }
            foreach (var p in structure.Paths)
            {
                if (existingPaths.Contains(p.Id))
                {
                    // Only a restored path needs writing; a live path is never modified by this pipeline.
                    if (!livePathsAtLoad.Contains(p.Id))
                        await PostgresParkingStructureRepository.Execute(db, tx, """
                            UPDATE parking_access_paths SET path_code=$2, from_unit_id=$3::uuid, to_unit_id=$4::uuid,
                            map_data=$5::jsonb, deleted_at=NULL WHERE id=$1
                            """, ct, p.Id, p.Code, p.FromUnitId, p.ToUnitId, p.MapData);
                }
                else
                {
                    if (await ReleasedPathAsync(p, ct) is { } released) throw released;
                    await PostgresParkingStructureRepository.Execute(db, tx, """
                        INSERT INTO parking_access_paths(id,tenant_id,site_id,path_code,from_unit_id,to_unit_id,map_data)
                        VALUES ($1,$2,$3,$4,$5::uuid,$6::uuid,$7::jsonb)
                        """, ct, p.Id, site.TenantId, site.Id, p.Code, p.FromUnitId, p.ToUnitId, p.MapData);
                }
            }
            await PostgresParkingStructureRepository.Execute(db, tx, "DELETE FROM structure_backup_policies WHERE site_id=$1", ct, siteId);
            foreach (var policy in structure.BackupPolicies)
                await PostgresParkingStructureRepository.Execute(db, tx, "INSERT INTO structure_backup_policies(id,tenant_id,site_id,unit_id,vehicle_type,count) VALUES ($1,$2,$3,$4,$5,$6)", ct, Guid.NewGuid(), site.TenantId, siteId, policy.UnitId, policy.VehicleType.ToString(), policy.Count);
            if (operationId is { } applied)
            {
                await PostgresParkingStructureRepository.Execute(
                    db, tx,
                    "UPDATE structure_operations SET physical_committed=TRUE, status='completed', reason=NULL, updated_at=now() WHERE id=$1 AND site_id=$2 AND tenant_id=$3",
                    ct, applied, siteId, owner.TenantId);
            }

            var after = PostgresParkingStructureRepository.AuditState(structure);
            var layoutChanged = !string.Equals(before, after, StringComparison.Ordinal) ||
                structure.Site.TotalPhysicalCapacity != structure.Slots.Count;
            await PostgresParkingStructureRepository.Execute(db, tx, "INSERT INTO structure_change_audit(id,site_id,actor_id,operation_id,before_state,after_state) VALUES ($1,$2,$3,$4::uuid,$5::jsonb,$6::jsonb)", ct, Guid.NewGuid(), siteId, owner.UserId, operationId, before, after);
            if (markedSlot is { } marked)
            {
                await PostgresParkingStructureRepository.Execute(db, tx, "INSERT INTO structure_slot_audit(id,site_id,slot_id,actor_id,action,reason) VALUES ($1,$2,$3,$4,$5,$6)", ct, Guid.NewGuid(), siteId, marked, owner.UserId, structure.Slots.Single(slot => slot.Id == marked).ReservationState == "BACKUP" ? "MARK_BACKUP" : "RELEASE_BACKUP", reason);
            }

            var configVersionAfter = await ReadConfigurationVersionAsync(site.TenantId, site.Id, ct);

            if (layoutChanged)
            {
                var changeId = Guid.NewGuid();
                var occurredAt = timeProvider.GetUtcNow();
                var membershipUpdates = await CollectMembershipUpdatesAsync(site.TenantId, occurredAt, ct);
                var restrictionEventIds = membershipUpdates.EventIds;

                var structureFact = StructureChangeFactBuilder.Build(
                    structure,
                    liveSlotsByIdAtLoad,
                    releasedSlotsAtLoad,
                    liveUnitsAtLoad,
                    hasStructureMutation: true,
                    eventId: Guid.NewGuid(),
                    changeId: changeId,
                    operationId: operationId,
                    occurredAtUtc: occurredAt,
                    configurationVersionBefore: configVersionBefore,
                    configurationVersionAfter: configVersionAfter,
                    restrictionEventIds: restrictionEventIds);

                if (structurePublisher is not null && structureFact is not null)
                {
                    await txScope.StageRequiredAsync(async token =>
                    {
                        await structurePublisher.StageChangedAsync(structureFact, token);

                        if (maintenancePublisher is not null)
                        {
                            foreach (var maintenanceEvent in membershipUpdates.MaintenanceEvents)
                                await maintenancePublisher.StageChangedAsync(maintenanceEvent, token);
                        }

                        if (restrictionPublisher is not null)
                        {
                            foreach (var restrictionEvent in membershipUpdates.RestrictionEvents)
                                await restrictionPublisher.StageRestrictedAsync(restrictionEvent, token);
                        }
                    }, ct);
                }

                await txScope.StageAsync(
                    layoutInvalidations,
                    site.TenantId,
                    siteId,
                    [LayoutInvalidationResources.Structure, LayoutInvalidationResources.FullLayout, LayoutInvalidationResources.CapacitySummary],
                    ct);

                await txScope.CommitWithoutStagingAsync(ct);
            }
            else
            {
                await txScope.CommitWithoutStagingAsync(ct);
            }
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new StructureException("DUPLICATE_IDENTIFIER", "Structure identifier already exists.");
        }
    }

    private async Task<Guid?> ReadConfigurationVersionAsync(Guid tenantId, Guid targetSiteId, CancellationToken ct)
    {
        await using var existsCmd = PostgresParkingStructureRepository.Command(
            db, tx, "SELECT to_regclass('facility_discovery_publications') IS NOT NULL");
        if (!Equals(await existsCmd.ExecuteScalarAsync(ct), true))
            return null;

        await using var versionCmd = PostgresParkingStructureRepository.Command(
            db, tx,
            "SELECT configuration_version FROM facility_discovery_publications WHERE site_id=$1 AND tenant_id=$2",
            targetSiteId, tenantId);
        return await versionCmd.ExecuteScalarAsync(ct) is Guid version ? version : null;
    }

    private async Task<(IReadOnlyList<Guid> EventIds, IReadOnlyList<FacilityMaintenanceChangedV1> MaintenanceEvents, IReadOnlyList<FacilityCapacityRestrictedV1> RestrictionEvents)>
        CollectMembershipUpdatesAsync(Guid tenantId, DateTimeOffset occurredAt, CancellationToken ct)
    {
        var affectedUnitIds = StructureChangeFactBuilder.GetMembershipAffectedUnitIds(
            structure, liveSlotsByIdAtLoad, releasedSlotsAtLoad);
        if (affectedUnitIds.Count == 0 || (maintenancePublisher is null && restrictionPublisher is null))
            return ([], [], []);

        var affectedPaths = await LoadUnitPathsAsync(tenantId, affectedUnitIds, ct);
        if (affectedPaths.Count == 0)
            return ([], [], []);

        var eventIds = new List<Guid>();
        var maintenanceEvents = new List<FacilityMaintenanceChangedV1>();
        var restrictionEvents = new List<FacilityCapacityRestrictedV1>();

        if (maintenancePublisher is not null)
        {
            var windows = new List<(Guid Id, Guid? UnitId, DateTime Start, DateTime End, string Reason, long Revision)>();
            await using (var cmd = PostgresParkingStructureRepository.Command(db, tx, """
                SELECT id, unit_id, lower(service_window), upper(service_window), reason, revision
                FROM structure_maintenance_windows
                WHERE tenant_id=$1 AND site_id=$2 AND cancelled_at IS NULL
                  AND upper(service_window) > $3 AND slot_id IS NULL
                FOR UPDATE
                """, tenantId, siteId, occurredAt.UtcDateTime))
            await using (var r = await cmd.ExecuteReaderAsync(ct))
            {
                while (await r.ReadAsync(ct))
                {
                    windows.Add((
                        r.GetGuid(0),
                        r.IsDBNull(1) ? null : r.GetGuid(1),
                        r.GetDateTime(2),
                        r.GetDateTime(3),
                        r.GetString(4),
                        r.GetInt64(5)));
                }
            }

            foreach (var window in windows)
            {
                if (!await ScopeCoversAnyAffectedUnitAsync(tenantId, window.UnitId, affectedUnitIds, affectedPaths, ct))
                    continue;

                await using var bump = PostgresParkingStructureRepository.Command(db, tx,
                    "UPDATE structure_maintenance_windows SET revision = revision + 1 WHERE id = $1 RETURNING revision",
                    window.Id);
                var newRevision = Convert.ToInt64(await bump.ExecuteScalarAsync(ct));
                var (scopedUnitIds, slotIds) = await ResolveMaintenanceScopeAsync(tenantId, window.UnitId, ct);
                var evtId = Guid.NewGuid();
                eventIds.Add(evtId);
                maintenanceEvents.Add(new FacilityMaintenanceChangedV1(
                    EventId: evtId,
                    SchemaVersion: FacilityMaintenanceTopology.CurrentSchemaVersion,
                    MaintenanceId: window.Id,
                    Revision: newRevision,
                    OccurredAtUtc: occurredAt,
                    TenantId: tenantId,
                    SiteId: siteId,
                    ChangeType: "UPSERTED",
                    Source: "SCHEDULED",
                    Scope: window.UnitId is null ? "SITE" : "UNIT",
                    UnitId: window.UnitId,
                    ScopedUnitIds: scopedUnitIds,
                    SlotIds: slotIds,
                    StartAtUtc: new DateTimeOffset(DateTime.SpecifyKind(window.Start, DateTimeKind.Utc)),
                    EndAtUtc: new DateTimeOffset(DateTime.SpecifyKind(window.End, DateTimeKind.Utc)),
                    Reason: window.Reason));
            }
        }

        if (restrictionPublisher is not null)
        {
            var restrictions = new List<(Guid Id, string Mode, string Scope, Guid? UnitId, string Reason, DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveUntil)>();
            await using (var cmd = PostgresParkingStructureRepository.Command(db, tx, """
                SELECT id, mode, scope, unit_id, reason, effective_from, effective_until
                FROM structure_emergency_restrictions
                WHERE tenant_id=$1 AND site_id=$2 AND released_at IS NULL
                  AND (effective_until IS NULL OR effective_until > $3)
                  AND scope IN ('SITE', 'UNIT')
                FOR UPDATE
                """, tenantId, siteId, occurredAt))
            await using (var r = await cmd.ExecuteReaderAsync(ct))
            {
                while (await r.ReadAsync(ct))
                {
                    restrictions.Add((
                        r.GetGuid(0),
                        r.GetString(1),
                        r.GetString(2),
                        r.IsDBNull(3) ? null : r.GetGuid(3),
                        r.GetString(4),
                        new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(5), DateTimeKind.Utc)),
                        r.IsDBNull(6) ? null : new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(6), DateTimeKind.Utc))));
                }
            }

            foreach (var restriction in restrictions)
            {
                if (!await ScopeCoversAnyAffectedUnitAsync(tenantId, restriction.UnitId, affectedUnitIds, affectedPaths, ct))
                    continue;

                var updatedSlotIds = await ResolveRestrictionSlotIdsAsync(tenantId, restriction.Scope, restriction.UnitId, ct);
                await PostgresParkingStructureRepository.Execute(
                    db, tx,
                    "UPDATE structure_emergency_restrictions SET affected_slot_ids = $2::jsonb WHERE id = $1",
                    ct, restriction.Id, JsonSerializer.Serialize(updatedSlotIds));

                var evtId = Guid.NewGuid();
                eventIds.Add(evtId);
                restrictionEvents.Add(new FacilityCapacityRestrictedV1(
                    EventId: evtId,
                    SchemaVersion: FacilityCapacityRestrictionTopology.CurrentSchemaVersion,
                    OccurredAt: occurredAt,
                    TenantId: tenantId,
                    SiteId: siteId,
                    RestrictionId: restriction.Id,
                    Mode: restriction.Mode,
                    Scope: restriction.Scope,
                    UnitId: restriction.UnitId,
                    AffectedSlotIds: updatedSlotIds,
                    EffectiveFrom: restriction.EffectiveFrom,
                    EffectiveUntil: restriction.EffectiveUntil,
                    Reason: restriction.Reason));
            }
        }

        return (eventIds, maintenanceEvents, restrictionEvents);
    }

    private async Task<List<string>> LoadUnitPathsAsync(Guid tenantId, HashSet<Guid> unitIds, CancellationToken ct)
    {
        var paths = new List<string>();
        var idParam = new NpgsqlParameter { Value = unitIds.ToArray(), NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Uuid };
        await using var cmd = PostgresParkingStructureRepository.Command(
            db, tx,
            "SELECT path FROM spatial_units WHERE tenant_id=$1 AND site_id=$2 AND id = ANY($3::uuid[])",
            tenantId, siteId, idParam);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            paths.Add(r.GetString(0));
        return paths;
    }

    private async Task<bool> ScopeCoversAnyAffectedUnitAsync(
        Guid tenantId,
        Guid? scopeUnitId,
        HashSet<Guid> affectedUnitIds,
        IReadOnlyList<string> affectedPaths,
        CancellationToken ct)
    {
        if (scopeUnitId is null)
            return true;
        if (affectedUnitIds.Contains(scopeUnitId.Value))
            return true;

        await using var cmd = PostgresParkingStructureRepository.Command(
            db, tx,
            "SELECT path FROM spatial_units WHERE id=$1 AND site_id=$2 AND tenant_id=$3 AND deleted_at IS NULL",
            scopeUnitId.Value, siteId, tenantId);
        if (await cmd.ExecuteScalarAsync(ct) is not string scopePath)
            return false;

        return affectedPaths.Any(path => path.StartsWith(scopePath, StringComparison.Ordinal));
    }

    private async Task<(IReadOnlyList<Guid> UnitIds, IReadOnlyList<Guid> SlotIds)> ResolveMaintenanceScopeAsync(
        Guid tenantId,
        Guid? unitId,
        CancellationToken ct)
    {
        var units = new List<Guid>();
        var slots = new List<Guid>();

        if (unitId is null)
        {
            await using (var unitCmd = PostgresParkingStructureRepository.Command(
                db, tx,
                "SELECT id FROM spatial_units WHERE site_id=$1 AND tenant_id=$2 AND deleted_at IS NULL ORDER BY path",
                siteId, tenantId))
            await using (var r = await unitCmd.ExecuteReaderAsync(ct))
                while (await r.ReadAsync(ct)) units.Add(r.GetGuid(0));

            await using (var slotCmd = PostgresParkingStructureRepository.Command(
                db, tx,
                "SELECT id FROM parking_slots WHERE site_id=$1 AND tenant_id=$2 AND deleted_at IS NULL ORDER BY slot_code",
                siteId, tenantId))
            await using (var r = await slotCmd.ExecuteReaderAsync(ct))
                while (await r.ReadAsync(ct)) slots.Add(r.GetGuid(0));

            return (units, slots);
        }

        await using (var unitCmd = PostgresParkingStructureRepository.Command(db, tx, """
            SELECT subtree.id
            FROM spatial_units target
            JOIN spatial_units subtree
              ON subtree.site_id = target.site_id AND subtree.tenant_id = target.tenant_id
             AND subtree.deleted_at IS NULL AND subtree.path LIKE target.path || '%'
            WHERE target.id=$1 AND target.site_id=$2 AND target.tenant_id=$3 AND target.deleted_at IS NULL
            ORDER BY subtree.path
            """, unitId.Value, siteId, tenantId))
        await using (var r = await unitCmd.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct)) units.Add(r.GetGuid(0));

        await using (var slotCmd = PostgresParkingStructureRepository.Command(db, tx, """
            SELECT slot.id
            FROM spatial_units target
            JOIN spatial_units subtree
              ON subtree.site_id = target.site_id AND subtree.tenant_id = target.tenant_id
             AND subtree.deleted_at IS NULL AND subtree.path LIKE target.path || '%'
            JOIN parking_slots slot
              ON slot.spatial_unit_id = subtree.id AND slot.deleted_at IS NULL
            WHERE target.id=$1 AND target.site_id=$2 AND target.tenant_id=$3 AND target.deleted_at IS NULL
            ORDER BY slot.slot_code
            """, unitId.Value, siteId, tenantId))
        await using (var r = await slotCmd.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct)) slots.Add(r.GetGuid(0));

        return (units, slots);
    }

    private async Task<IReadOnlyList<Guid>> ResolveRestrictionSlotIdsAsync(
        Guid tenantId,
        string scope,
        Guid? unitId,
        CancellationToken ct)
    {
        var ids = new List<Guid>();
        if (scope == EmergencyRestrictionRules.UnitScope && unitId is { } targetUnit)
        {
            await using var cmd = PostgresParkingStructureRepository.Command(db, tx, """
                SELECT slot.id
                FROM parking_slots slot
                JOIN spatial_units subtree ON subtree.id = slot.spatial_unit_id AND subtree.deleted_at IS NULL
                JOIN spatial_units target
                    ON target.id = $3 AND target.site_id = $2 AND target.tenant_id = $1
                   AND target.deleted_at IS NULL
                WHERE slot.tenant_id = $1 AND slot.site_id = $2 AND slot.deleted_at IS NULL
                  AND subtree.path LIKE target.path || '%'
                ORDER BY slot.slot_code
                """, tenantId, siteId, targetUnit);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct)) ids.Add(r.GetGuid(0));
            return ids;
        }

        await using var siteCmd = PostgresParkingStructureRepository.Command(db, tx, """
            SELECT slot.id
            FROM parking_slots slot
            WHERE slot.tenant_id = $1 AND slot.site_id = $2 AND slot.deleted_at IS NULL
            ORDER BY slot.slot_code
            """, tenantId, siteId);
        await using var siteReader = await siteCmd.ExecuteReaderAsync(ct);
        while (await siteReader.ReadAsync(ct)) ids.Add(siteReader.GetGuid(0));
        return ids;
    }

    // A create never resurrects a released row: it is checked in the same transaction as the INSERT,
    // so naming a released identifier writes nothing and asks the Owner to restore it explicitly.
    private async Task<ReleasedIdentifierException?> ReleasedSlotAsync(ParkingSlot slot, CancellationToken ct)
    {
        await using var cmd = PostgresParkingStructureRepository.Command(db, tx, """
            SELECT id, slot_code, deleted_at FROM parking_slots
            WHERE tenant_id=$1 AND site_id=$2 AND deleted_at IS NOT NULL AND upper(slot_code)=upper($3)
            LIMIT 1
            """, structure.Site.TenantId, siteId, slot.Code);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return null;
        return new(r.GetGuid(0), r.GetString(1), r.GetDateTime(2),
            "This slot code belongs to a released slot; restore it explicitly.");
    }

    private async Task<ReleasedIdentifierException?> ReleasedUnitAsync(SpatialUnit unit, CancellationToken ct)
    {
        await using var cmd = PostgresParkingStructureRepository.Command(db, tx, """
            SELECT id, name, deleted_at FROM spatial_units
            WHERE tenant_id=$1 AND site_id=$2 AND deleted_at IS NOT NULL
              AND parent_id IS NOT DISTINCT FROM $3::uuid
              AND lower(name)=lower($4) AND unit_type=$5
            LIMIT 1
            """, structure.Site.TenantId, siteId, unit.ParentId, unit.Name, unit.Type.ToString());
        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return null;
        return new(r.GetGuid(0), r.GetString(1), r.GetDateTime(2),
            "This unit name belongs to a released unit; restore it explicitly.");
    }

    private async Task<ReleasedIdentifierException?> ReleasedPathAsync(AccessPath path, CancellationToken ct)
    {
        await using var cmd = PostgresParkingStructureRepository.Command(db, tx, """
            SELECT id, path_code, deleted_at FROM parking_access_paths
            WHERE tenant_id=$1 AND site_id=$2 AND deleted_at IS NOT NULL AND upper(path_code)=upper($3)
            LIMIT 1
            """, structure.Site.TenantId, siteId, path.Code);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return null;
        return new(r.GetGuid(0), r.GetString(1), r.GetDateTime(2),
            "This path code belongs to a released path; restore it explicitly.");
    }

    public ValueTask DisposeAsync() => txScope.DisposeAsync();
}
