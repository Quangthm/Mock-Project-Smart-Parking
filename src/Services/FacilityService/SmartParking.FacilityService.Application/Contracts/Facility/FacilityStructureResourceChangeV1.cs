namespace SmartParking.Contracts.Facility;

public sealed record FacilityStructureResourceChangeV1(
    Guid SlotId,
    string Action,              // "ADDED" | "UPDATED" | "MOVED" | "REMOVED" | "RESTORED"
    Guid UnitId,
    string RegisteredCategory,  // "CAR" | "MOTORCYCLE" | "OVERSIZED"
    string AdministrativeState, // "OPERATIONAL" | "MAINTENANCE" | "UNKNOWN" | "BLOCKED"
    bool FixedBackup,
    bool Removed);
