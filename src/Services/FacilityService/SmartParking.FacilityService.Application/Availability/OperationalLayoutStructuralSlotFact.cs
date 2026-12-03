using SmartParking.FacilityService.Application.DTOs;

namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Per-slot structural evidence input used to derive the private .3b snapshot.
/// </summary>
public sealed record OperationalLayoutStructuralSlotFact(
    Guid SlotId,
    string SlotCode,
    string? Coordinates3D,
    string? RawSupportedVehicleType,
    PhysicalState PhysicalState,
    ReservationState ReservationState,
    bool IsBlockedByOverlay,
    bool IsVisible,
    IReadOnlySet<string>? CompatibleVehicleTypes);
