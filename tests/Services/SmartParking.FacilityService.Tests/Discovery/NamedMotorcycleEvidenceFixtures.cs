namespace SmartParking.FacilityService.Tests.Discovery;

/// <summary>
/// Isolated test fixtures for SPARK-408 (M01-M03). Never mutates the DEMO-HQ seed script.
/// </summary>
internal static class NamedMotorcycleEvidenceFixtures
{
    public static (
        MotorcycleSiteFixture Site,
        Guid EligibleSlotId,
        Guid OccupiedOrdinarySlotId,
        Guid RestrictedSlotId,
        Guid FixedBackupSlotId,
        Guid UnknownBackupSlotId,
        Guid UnknownRestrictionSlotId,
        Guid DeletedSlotId) CreateNamedExhaustiveMotorcycleSite()
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var version = Guid.NewGuid();

        var eligibleSlotId = Guid.NewGuid();
        var occupiedOrdinarySlotId = Guid.NewGuid();
        var restrictedSlotId = Guid.NewGuid();
        var fixedBackupSlotId = Guid.NewGuid();
        var unknownBackupSlotId = Guid.NewGuid();
        var unknownRestrictionSlotId = Guid.NewGuid();
        var deletedSlotId = Guid.NewGuid();

        var slots = new[]
        {
            new MotorcycleSlotFixtureRecord(eligibleSlotId, siteId, tenantId, unitId, "MOTO-E01", "MOTORCYCLE", ["MOTORCYCLE"]),
            new MotorcycleSlotFixtureRecord(occupiedOrdinarySlotId, siteId, tenantId, unitId, "MOTO-E02", "MOTORCYCLE", ["MOTORCYCLE"], PhysicalState: "OCCUPIED"),
            new MotorcycleSlotFixtureRecord(restrictedSlotId, siteId, tenantId, unitId, "MOTO-E03", "MOTORCYCLE", ["MOTORCYCLE"], HasActiveRestriction: true),
            new MotorcycleSlotFixtureRecord(fixedBackupSlotId, siteId, tenantId, unitId, "MOTO-B01", "MOTORCYCLE", ["MOTORCYCLE"], ReservationState: "BACKUP"),
            new MotorcycleSlotFixtureRecord(unknownBackupSlotId, siteId, tenantId, unitId, "MOTO-U01", "MOTORCYCLE", ["MOTORCYCLE"], FixedBackupUnknown: true),
            new MotorcycleSlotFixtureRecord(unknownRestrictionSlotId, siteId, tenantId, unitId, "MOTO-U02", "MOTORCYCLE", ["MOTORCYCLE"], HasUnknownRestriction: true),
            new MotorcycleSlotFixtureRecord(deletedSlotId, siteId, tenantId, unitId, "MOTO-DEL", "MOTORCYCLE", ["MOTORCYCLE"], Deleted: true)
        };

        var site = new MotorcycleSiteFixture(
            siteId,
            tenantId,
            version,
            ["MOTORCYCLE"],
            new Dictionary<string, int>(),
            OwnerCertifiedNoMotorcyclePool: false,
            slots);

        return (
            site,
            eligibleSlotId,
            occupiedOrdinarySlotId,
            restrictedSlotId,
            fixedBackupSlotId,
            unknownBackupSlotId,
            unknownRestrictionSlotId,
            deletedSlotId);
    }

    public static MotorcycleSiteFixture CreateCertifiedCarOnlySite(bool ownerCertifiedNoMotorcyclePool)
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var slots = Enumerable.Range(1, 4)
            .Select(i => new MotorcycleSlotFixtureRecord(
                Guid.NewGuid(), siteId, tenantId, unitId, $"CAR-{i:00}", "CAR", ["CAR"]))
            .ToArray();

        return new MotorcycleSiteFixture(
            siteId,
            tenantId,
            Guid.NewGuid(),
            ["CAR"],
            new Dictionary<string, int> { ["CAR"] = 4 },
            ownerCertifiedNoMotorcyclePool,
            slots);
    }

    public static MotorcycleSiteFixture CreatePooledOnlyDemoHqEquivalentSite(bool ownerAttemptedCertification = false)
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var unitId = Guid.NewGuid();

        var standardSlots = Enumerable.Range(1, 36)
            .Select(i => new MotorcycleSlotFixtureRecord(
                Guid.NewGuid(), siteId, tenantId, unitId, $"CarParkingSpace_{i:000}", "CAR", ["CAR"]));
        var evSlots = Enumerable.Range(1, 12)
            .Select(i => new MotorcycleSlotFixtureRecord(
                Guid.NewGuid(), siteId, tenantId, unitId, $"PARKING_EV_CAR_{i:000}", "CAR", ["CAR"]));

        return new MotorcycleSiteFixture(
            siteId,
            tenantId,
            Guid.NewGuid(),
            ["CAR"],
            new Dictionary<string, int> { ["CAR"] = 48, ["MOTORCYCLE"] = 2 },
            ownerAttemptedCertification,
            standardSlots.Concat(evSlots).ToArray());
    }

    public static (
        MotorcycleSiteFixture Site,
        Guid[] CarSlotIds,
        Guid[] MotorcycleSlotIds) CreateDisjointCarAndMotorcycleSite(
        bool restrictFirstCarSlot = false,
        bool markSecondCarSlotBackup = false)
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var carUnitId = Guid.NewGuid();
        var motoUnitId = Guid.NewGuid();

        Guid[] carIds = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Guid[] motoIds = [Guid.NewGuid(), Guid.NewGuid()];

        var slots = new[]
        {
            new MotorcycleSlotFixtureRecord(carIds[0], siteId, tenantId, carUnitId, "CAR-01", "CAR", ["CAR"], HasActiveRestriction: restrictFirstCarSlot),
            new MotorcycleSlotFixtureRecord(carIds[1], siteId, tenantId, carUnitId, "CAR-02", "CAR", ["CAR"], ReservationState: markSecondCarSlotBackup ? "BACKUP" : null),
            new MotorcycleSlotFixtureRecord(carIds[2], siteId, tenantId, carUnitId, "CAR-03", "CAR", ["CAR"]),
            new MotorcycleSlotFixtureRecord(motoIds[0], siteId, tenantId, motoUnitId, "MOTO-01", "MOTORCYCLE", ["MOTORCYCLE"]),
            new MotorcycleSlotFixtureRecord(motoIds[1], siteId, tenantId, motoUnitId, "MOTO-02", "MOTORCYCLE", ["MOTORCYCLE"])
        };

        var site = new MotorcycleSiteFixture(
            siteId,
            tenantId,
            Guid.NewGuid(),
            ["CAR", "MOTORCYCLE"],
            new Dictionary<string, int>(),
            OwnerCertifiedNoMotorcyclePool: false,
            slots);

        return (site, carIds, motoIds);
    }

    public static MotorcycleSiteFixture CreateDualCategoryContradictorySite()
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var unitId = Guid.NewGuid();

        return new MotorcycleSiteFixture(
            siteId,
            tenantId,
            Guid.NewGuid(),
            ["CAR", "MOTORCYCLE"],
            new Dictionary<string, int>(),
            OwnerCertifiedNoMotorcyclePool: false,
            [
                new MotorcycleSlotFixtureRecord(
                    Guid.NewGuid(), siteId, tenantId, unitId, "DUAL-01", "CAR", ["CAR", "MOTORCYCLE"])
            ]);
    }

    public static MotorcycleSiteFixture CreateMissingCompatibilitySite()
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var unitId = Guid.NewGuid();

        return new MotorcycleSiteFixture(
            siteId,
            tenantId,
            Guid.NewGuid(),
            ["MOTORCYCLE"],
            new Dictionary<string, int>(),
            OwnerCertifiedNoMotorcyclePool: false,
            [
                new MotorcycleSlotFixtureRecord(
                    Guid.NewGuid(), siteId, tenantId, unitId, "NULL-01", null, [])
            ]);
    }

    public static MotorcycleSiteFixture CreateForeignScopeCompatibilitySite()
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var unitId = Guid.NewGuid();

        return new MotorcycleSiteFixture(
            siteId,
            tenantId,
            Guid.NewGuid(),
            ["MOTORCYCLE"],
            new Dictionary<string, int>(),
            OwnerCertifiedNoMotorcyclePool: false,
            [
                new MotorcycleSlotFixtureRecord(
                    Guid.NewGuid(), siteId, tenantId, unitId, "MOTO-FOREIGN", "MOTORCYCLE", ["MOTORCYCLE"],
                    HasForeignCompatibilityScope: true)
            ]);
    }
}
