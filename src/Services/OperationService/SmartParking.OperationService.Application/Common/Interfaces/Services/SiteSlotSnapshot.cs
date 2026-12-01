namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public sealed record SiteSlotSnapshot(
    Guid SlotId,
    string SlotCode,
    string SupportedVehicleType,
    string PhysicalState,
    string ReservationState);
