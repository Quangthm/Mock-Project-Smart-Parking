using System.Text;
using System.Text.Json;
using SmartParking.Contracts.Facility;
using SmartParking.FacilityService.Application.Common.Helpers;
using SmartParking.FacilityService.Domain;
using Xunit.Abstractions;

namespace SmartParking.FacilityService.Tests;

public sealed class FacilityStructureChangedFactTests(ITestOutputHelper output)
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Build_ReturnsNullForRealNoOp_AndEmitsEmptyResourcesForEmptyUnitAdd()
    {
        var site = new ParkingStructure(new(Guid.NewGuid(), Guid.NewGuid(), "S1", "Site 1", "1 Road", null, null, true, 0));
        var unitId = site.AddUnit(UnitType.ZONE, "Zone A", maxCapacity: 10);
        var slotId = site.AddSlot(unitId, "A01", VehicleType.CAR);
        var slotsAtLoad = site.Slots.ToDictionary(s => s.Id);
        var unitsAtLoad = site.Units.Select(u => u.Id).ToHashSet();

        var noOp = StructureChangeFactBuilder.Build(
            site, slotsAtLoad, new HashSet<Guid>(), unitsAtLoad,
            hasStructureMutation: false,
            eventId: Guid.NewGuid(), changeId: Guid.NewGuid(), operationId: null,
            occurredAtUtc: DateTimeOffset.UtcNow,
            configurationVersionBefore: null, configurationVersionAfter: null);
        Assert.Null(noOp);

        site.AddUnit(UnitType.ZONE, "Zone B", maxCapacity: 5);
        var emptyUnitFact = StructureChangeFactBuilder.Build(
            site, slotsAtLoad, new HashSet<Guid>(), unitsAtLoad,
            hasStructureMutation: true,
            eventId: Guid.NewGuid(), changeId: Guid.NewGuid(), operationId: null,
            occurredAtUtc: DateTimeOffset.UtcNow,
            configurationVersionBefore: null, configurationVersionAfter: null);

        Assert.NotNull(emptyUnitFact);
        Assert.Empty(emptyUnitFact!.Resources);
        Assert.Empty(emptyUnitFact.RemovedUnitIds);
        Assert.Equal("SITE_NOT_PUBLISHED_IN_DISCOVERY", emptyUnitFact.ConfigurationAfterNullReason);
        Assert.True(emptyUnitFact.ResourceEvidenceComplete);
        Assert.Equal(slotId, site.Slots[0].Id);
    }

    [Fact]
    public void Build_TracksAddedUpdatedMovedRemovedTombstoneRestoredAndRemovedUnits()
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var zoneA = new SpatialUnit(Guid.NewGuid(), null, $"/{siteId}/a/", UnitType.ZONE, "Zone A", 0);
        var zoneB = new SpatialUnit(Guid.NewGuid(), null, $"/{siteId}/b/", UnitType.ZONE, "Zone B", 0);
        var emptyZoneC = new SpatialUnit(Guid.NewGuid(), null, $"/{siteId}/c/", UnitType.ZONE, "Zone C", 0);

        var movedSlot = new ParkingSlot(Guid.NewGuid(), zoneA.Id, "M01", VehicleType.CAR, SlotType.STANDARD);
        var updatedSlot = new ParkingSlot(Guid.NewGuid(), zoneA.Id, "U01", VehicleType.CAR, SlotType.STANDARD);
        var removedSlot = new ParkingSlot(Guid.NewGuid(), zoneA.Id, "R01", VehicleType.MOTORCYCLE, SlotType.STANDARD);
        var restoredCandidate = new ParkingSlot(Guid.NewGuid(), zoneB.Id, "RES01", VehicleType.CAR, SlotType.EV);

        var structure = new ParkingStructure(
            new SiteProfile(siteId, tenantId, "S2", "Site 2", "2 Road", null, null, true, 3),
            units: [zoneA, zoneB, emptyZoneC],
            slots: [movedSlot, updatedSlot, removedSlot],
            releasedSlots: [restoredCandidate]);

        var liveSlotsAtLoad = structure.Slots.ToDictionary(s => s.Id);
        var releasedSlotsAtLoad = structure.ReleasedSlots.Select(s => s.Id).ToHashSet();
        var liveUnitsAtLoad = structure.Units.Select(u => u.Id).ToHashSet();

        structure.MoveSlot(movedSlot.Id, zoneB.Id, "M01");
        structure.ConfigureSlot(updatedSlot.Id, VehicleType.CAR, SlotType.VIP, null, null);
        structure.MarkBackup(updatedSlot.Id, true);
        structure.RemoveSlot(removedSlot.Id);
        structure.RestoreSlot(restoredCandidate.Id);
        var addedSlotId = structure.AddSlot(zoneB.Id, "NEW01", VehicleType.CAR);
        structure.RemoveUnit(emptyZoneC.Id);

        var restrictionEvt = Guid.NewGuid();
        var configBefore = Guid.NewGuid();
        var fact = StructureChangeFactBuilder.Build(
            structure, liveSlotsAtLoad, releasedSlotsAtLoad, liveUnitsAtLoad,
            hasStructureMutation: true,
            eventId: Guid.NewGuid(), changeId: Guid.NewGuid(), operationId: Guid.NewGuid(),
            occurredAtUtc: DateTimeOffset.UtcNow,
            configurationVersionBefore: configBefore,
            configurationVersionAfter: null,
            restrictionEventIds: [restrictionEvt, restrictionEvt]);

        Assert.NotNull(fact);
        Assert.Equal("DISCOVERY_PUBLICATION_WITHDRAWN_ON_SITE_EDIT", fact!.ConfigurationAfterNullReason);
        Assert.Equal([emptyZoneC.Id], fact.RemovedUnitIds);
        Assert.Equal([restrictionEvt], fact.RestrictionEventIds);
        Assert.Equal(5, fact.Resources.Count);

        var byId = fact.Resources.ToDictionary(r => r.SlotId);
        Assert.Equal(("MOVED", false, zoneB.Id), (byId[movedSlot.Id].Action, byId[movedSlot.Id].Removed, byId[movedSlot.Id].UnitId));
        Assert.Equal(("UPDATED", false, true), (byId[updatedSlot.Id].Action, byId[updatedSlot.Id].Removed, byId[updatedSlot.Id].FixedBackup));
        Assert.Equal(("REMOVED", true, false, "MOTORCYCLE"),
            (byId[removedSlot.Id].Action, byId[removedSlot.Id].Removed, byId[removedSlot.Id].FixedBackup, byId[removedSlot.Id].RegisteredCategory));
        Assert.Equal(("RESTORED", false), (byId[restoredCandidate.Id].Action, byId[restoredCandidate.Id].Removed));
        Assert.Equal(("ADDED", false), (byId[addedSlotId].Action, byId[addedSlotId].Removed));

        var affectedUnits = StructureChangeFactBuilder.GetMembershipAffectedUnitIds(
            structure, liveSlotsAtLoad, releasedSlotsAtLoad);
        Assert.Contains(zoneA.Id, affectedUnits);
        Assert.Contains(zoneB.Id, affectedUnits);
        Assert.DoesNotContain(emptyZoneC.Id, affectedUnits);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(48)]
    [InlineData(250)]
    [InlineData(500)]
    [InlineData(1000)]
    [InlineData(2000)]
    public void E03_RepresentativeSerializedUtf8ByteSize_IsMeasuredAndWithinBounds(int slotCount)
    {
        var unitId = Guid.NewGuid();
        var resources = Enumerable.Range(0, slotCount)
            .Select(i => new FacilityStructureResourceChangeV1(
                SlotId: Guid.NewGuid(),
                Action: i % 2 == 0 ? "ADDED" : "UPDATED",
                UnitId: unitId,
                RegisteredCategory: i % 5 == 0 ? "MOTORCYCLE" : "CAR",
                AdministrativeState: "OPERATIONAL",
                FixedBackup: i % 20 == 0,
                Removed: false))
            .ToArray();

        var fact = new FacilityStructureChangedV1(
            SchemaVersion: FacilityStructureTopology.CurrentSchemaVersion,
            EventId: Guid.NewGuid(),
            ChangeId: Guid.NewGuid(),
            OperationId: Guid.NewGuid(),
            TenantId: Guid.NewGuid(),
            SiteId: Guid.NewGuid(),
            OccurredAtUtc: DateTimeOffset.UtcNow,
            ConfigurationVersionBefore: Guid.NewGuid(),
            ConfigurationVersionAfter: Guid.NewGuid(),
            ConfigurationAfterNullReason: null,
            Resources: resources,
            RemovedUnitIds: [],
            RestrictionEventIds: [],
            ResourceEvidenceComplete: true);

        var json = JsonSerializer.Serialize(fact, SerializerOptions);
        var byteCount = Encoding.UTF8.GetByteCount(json);
        output.WriteLine($"E03 FacilityStructureChangedV1 slotCount={slotCount} utf8Bytes={byteCount} ({byteCount / 1024.0:F2} KiB)");

        Assert.True(byteCount > 0);
        // Representative single-site payload stays well below the proposed 512 KiB uncompressed UTF-8 threshold.
        Assert.True(byteCount < 512 * 1024, $"Expected payload for {slotCount} slots ({byteCount} bytes) to fit under 512 KiB.");
    }
}
