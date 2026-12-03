namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record CompatibleAlternativeSlotDto(
    Guid SlotId,
    string SlotCode,
    string SupportedVehicleType,
    string PhysicalState,
    string ReservationState);
