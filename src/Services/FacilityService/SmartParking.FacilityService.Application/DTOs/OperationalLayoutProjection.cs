using System.Text.Json;
using System.Text.Json.Serialization;
using SmartParking.FacilityService.Application.Availability;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Application.DTOs;

// Wire contract for GET /api/parking-lots/{id}/operational-layout.
// Source of truth: docs/03-design/api/3d-digital-twin-openapi.yaml (v1.2.0).
public static class OperationalLayoutContract
{
    public const string Version = "1.2.0";
    public const int StalenessThresholdSeconds = 30;
}

public enum PhysicalState { AVAILABLE, OCCUPIED, UNKNOWN, MAINTENANCE, UNAVAILABLE }
public enum ReservationState { UNRESERVED, RESERVED, PROTECTED, BACKUP }
public enum SessionType { STANDARD, EV_CHARGING, RESERVED, VIP }

public sealed record OperationalLayoutProjectionDto(
    Guid SiteId,
    string SiteCode,
    string SiteName,
    string ContractVersion,
    DateTimeOffset GeneratedAt,
    bool IsFresh,
    int StalenessThresholdSeconds,
    LayoutMetricsDto Metrics,
    IReadOnlyList<FloorProjectionDto> Floors,
    IReadOnlyList<SlotVisualStateDto> Slots,
    // v1.3.0 additions: omitted from the v1.2.0 wire shape while null so the current
    // contract envelope is preserved until the version is bumped.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DateTimeOffset? TelemetryHeartbeatAt = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DriverReservationDto? DriverReservation = null,
    // DE-13 service availability: omitted from the wire shape while the site has no
    // live maintenance window so the v1.2.0 envelope is preserved.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    OperationalServiceAvailabilityDto? ServiceAvailability = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    OperationalLayoutPrivateAvailabilityDto? PrivateAvailability = null,
    [property: JsonIgnore]
    OperationalLayoutStructuralSnapshot? StructuralSnapshot = null);

public sealed record OperationalMaintenanceWindowDto(
    Guid Id,
    Guid? UnitId,
    Guid? SlotId,
    DateTimeOffset Start,
    DateTimeOffset End,
    string Reason,
    string EnforcementState);

public sealed record OperationalServiceAvailabilityDto(
    string State,
    DateTimeOffset? ClosedUntil,
    string? Reason,
    IReadOnlyList<OperationalMaintenanceWindowDto> ActiveWindows);

public sealed record DriverReservationDto(
    Guid ReservationId,
    bool IsReallocated,
    PositionScopeDto RequestedPosition,
    AllocatedPositionDto? AllocatedPosition);

public sealed record PositionScopeDto(
    string Scope, // "SLOT" | "ZONE"
    Guid? SlotId,
    Guid? ZoneId);

public sealed record AllocatedPositionDto(
    string Scope, // "SLOT" | "ZONE"
    Guid? SlotId,
    Guid AllocationId,
    string AllocationStatus); // "RESERVED" | "OCCUPIED"

public sealed record LayoutMetricsDto(
    int TotalPhysicalCapacity,
    int OccupiedCount,
    int ReservedCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? AvailableCarSlots,
    MotorcycleCapacityDto MotorcycleCapacity,
    IReadOnlyList<ZoneCapacityDto> ZoneCapacities);

public sealed record MotorcycleCapacityDto(
    int MaxCapacity,
    int OccupiedCount,
    int AvailableCount);

public sealed record ZoneCapacityDto(
    Guid ZoneId,
    string ZoneCode,
    string FloorCode,
    string? Name,
    int MaxCapacity,
    int OccupiedCount,
    int AllocatedSlotCount,
    int ZoneOnlyReservedCount);

public sealed record FloorProjectionDto(
    Guid FloorId,
    string FloorCode,
    string Name,
    int Level,
    int MaxCapacity);

public sealed record SlotVisualStateDto(
    Guid SlotId,
    string SlotCode,
    Guid FloorId,
    string FloorCode,
    string? ZoneCode,
    string? RowCode,
    VehicleType SupportedVehicleType,
    SlotType SlotType,
    PhysicalState PhysicalState,
    ReservationState ReservationState,
    SessionType? SessionType,
    bool IsEvCharging,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? IsBookable,
    [property: JsonPropertyName("coordinates3d")] JsonElement? Coordinates3D,
    JsonElement? Features,
    JsonElement? OperatorContext,
    DateTimeOffset UpdatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    SlotPrivateAvailabilityDto? Availability = null);
