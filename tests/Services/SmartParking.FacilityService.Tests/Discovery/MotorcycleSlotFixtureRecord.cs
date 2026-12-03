namespace SmartParking.FacilityService.Tests.Discovery;

internal sealed record MotorcycleSlotFixtureRecord(
    Guid SlotId,
    Guid SiteId,
    Guid TenantId,
    Guid UnitId,
    string SlotCode,
    string? PrimaryVehicleType,
    IReadOnlyList<string> CompatibleCategories,
    string PhysicalState = "AVAILABLE",
    string? ReservationState = null,
    bool Deleted = false,
    bool HasBrokenAncestry = false,
    bool HasForeignCompatibilityScope = false,
    bool HasActiveRestriction = false,
    bool HasUnknownRestriction = false,
    bool FixedBackupUnknown = false);
