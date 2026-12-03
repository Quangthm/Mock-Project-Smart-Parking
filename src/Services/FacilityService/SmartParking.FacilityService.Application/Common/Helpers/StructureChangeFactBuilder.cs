using SmartParking.Contracts.Facility;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Application.Common.Helpers;

/// <summary>
/// Builds minimal authoritative FacilityStructureChangedV1 facts from a committed ParkingStructure diff.
/// </summary>
public static class StructureChangeFactBuilder
{
    public static FacilityStructureChangedV1? Build(
        ParkingStructure structure,
        IReadOnlyDictionary<Guid, ParkingSlot> liveSlotsAtLoad,
        IReadOnlySet<Guid> releasedSlotsAtLoad,
        IReadOnlySet<Guid> liveUnitsAtLoad,
        bool hasStructureMutation,
        Guid eventId,
        Guid changeId,
        Guid? operationId,
        DateTimeOffset occurredAtUtc,
        Guid? configurationVersionBefore,
        Guid? configurationVersionAfter,
        IReadOnlyList<Guid>? restrictionEventIds = null)
    {
        ArgumentNullException.ThrowIfNull(structure);
        ArgumentNullException.ThrowIfNull(liveSlotsAtLoad);
        ArgumentNullException.ThrowIfNull(releasedSlotsAtLoad);
        ArgumentNullException.ThrowIfNull(liveUnitsAtLoad);

        if (!hasStructureMutation)
            return null;

        var resources = new List<FacilityStructureResourceChangeV1>();
        var currentSlotsById = structure.Slots.ToDictionary(s => s.Id);

        foreach (var after in structure.Slots)
        {
            if (!liveSlotsAtLoad.TryGetValue(after.Id, out var before))
            {
                var action = releasedSlotsAtLoad.Contains(after.Id) ? "RESTORED" : "ADDED";
                resources.Add(ToResourceChange(after, action, removed: false));
                continue;
            }

            if (before.UnitId != after.UnitId)
            {
                resources.Add(ToResourceChange(after, "MOVED", removed: false));
            }
            else if (HasSlotMetadataChanged(before, after))
            {
                resources.Add(ToResourceChange(after, "UPDATED", removed: false));
            }
        }

        foreach (var before in liveSlotsAtLoad.Values)
        {
            if (!currentSlotsById.ContainsKey(before.Id))
            {
                resources.Add(ToResourceChange(before, "REMOVED", removed: true));
            }
        }

        var orderedResources = resources
            .OrderBy(r => r.SlotId)
            .ToArray();

        var currentUnitIds = structure.Units.Select(u => u.Id).ToHashSet();
        var removedUnitIds = liveUnitsAtLoad
            .Where(id => !currentUnitIds.Contains(id))
            .OrderBy(id => id)
            .ToArray();

        var orderedRestrictionEventIds = (restrictionEventIds ?? [])
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        var configurationAfterNullReason = configurationVersionAfter.HasValue
            ? null
            : configurationVersionBefore.HasValue
                ? "DISCOVERY_PUBLICATION_WITHDRAWN_ON_SITE_EDIT"
                : "SITE_NOT_PUBLISHED_IN_DISCOVERY";

        return new FacilityStructureChangedV1(
            SchemaVersion: FacilityStructureTopology.CurrentSchemaVersion,
            EventId: eventId,
            ChangeId: changeId,
            OperationId: operationId,
            TenantId: structure.Site.TenantId,
            SiteId: structure.Site.Id,
            OccurredAtUtc: occurredAtUtc,
            ConfigurationVersionBefore: configurationVersionBefore,
            ConfigurationVersionAfter: configurationVersionAfter,
            ConfigurationAfterNullReason: configurationAfterNullReason,
            Resources: orderedResources,
            RemovedUnitIds: removedUnitIds,
            RestrictionEventIds: orderedRestrictionEventIds,
            ResourceEvidenceComplete: true);
    }

    public static FacilityStructureChangedV1 BuildSiteCreated(
        SiteProfile site,
        Guid eventId,
        Guid changeId,
        DateTimeOffset occurredAtUtc)
    {
        ArgumentNullException.ThrowIfNull(site);

        return new FacilityStructureChangedV1(
            SchemaVersion: FacilityStructureTopology.CurrentSchemaVersion,
            EventId: eventId,
            ChangeId: changeId,
            OperationId: null,
            TenantId: site.TenantId,
            SiteId: site.Id,
            OccurredAtUtc: occurredAtUtc,
            ConfigurationVersionBefore: null,
            ConfigurationVersionAfter: null,
            ConfigurationAfterNullReason: "SITE_NOT_PUBLISHED_IN_DISCOVERY",
            Resources: [],
            RemovedUnitIds: [],
            RestrictionEventIds: [],
            ResourceEvidenceComplete: true);
    }

    public static HashSet<Guid> GetMembershipAffectedUnitIds(
        ParkingStructure structure,
        IReadOnlyDictionary<Guid, ParkingSlot> liveSlotsAtLoad,
        IReadOnlySet<Guid> releasedSlotsAtLoad)
    {
        ArgumentNullException.ThrowIfNull(structure);
        ArgumentNullException.ThrowIfNull(liveSlotsAtLoad);
        ArgumentNullException.ThrowIfNull(releasedSlotsAtLoad);

        var affected = new HashSet<Guid>();
        var currentSlotsById = structure.Slots.ToDictionary(s => s.Id);

        foreach (var after in structure.Slots)
        {
            if (!liveSlotsAtLoad.TryGetValue(after.Id, out var before))
            {
                affected.Add(after.UnitId);
            }
            else if (before.UnitId != after.UnitId)
            {
                affected.Add(before.UnitId);
                affected.Add(after.UnitId);
            }
        }

        foreach (var before in liveSlotsAtLoad.Values)
        {
            if (!currentSlotsById.ContainsKey(before.Id))
            {
                affected.Add(before.UnitId);
            }
        }

        return affected;
    }

    private static FacilityStructureResourceChangeV1 ToResourceChange(
        ParkingSlot slot,
        string action,
        bool removed)
        => new(
            SlotId: slot.Id,
            Action: action,
            UnitId: slot.UnitId,
            RegisteredCategory: slot.VehicleType.ToString(),
            AdministrativeState: slot.OperationalStatus.ToString(),
            FixedBackup: string.Equals(slot.ReservationState, "BACKUP", StringComparison.Ordinal),
            Removed: removed);

    private static bool HasSlotMetadataChanged(ParkingSlot before, ParkingSlot after)
    {
        if (!string.Equals(before.Code, after.Code, StringComparison.Ordinal) ||
            before.VehicleType != after.VehicleType ||
            before.Type != after.Type ||
            before.OperationalStatus != after.OperationalStatus ||
            !string.Equals(before.ReservationState, after.ReservationState, StringComparison.Ordinal))
        {
            return true;
        }

        return !before.VehicleTypes.SequenceEqual(after.VehicleTypes);
    }
}
