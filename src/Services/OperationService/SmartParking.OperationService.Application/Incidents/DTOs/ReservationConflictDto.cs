namespace SmartParking.OperationService.Application.Incidents.DTOs;

public sealed record ReservationConflictDto(
    Guid ReservationId,
    Guid SiteId,
    Guid? RequestedSlotId,
    Guid? ActiveClaimSlotId,
    string VehicleType,
    string ReservationStatus,
    string ConflictReason,
    int Version,
    DateTimeOffset ExpectedStartTime,
    DateTimeOffset ExpectedEndTime,
    IReadOnlyList<CompatibleAlternativeSlotDto> CompatibleAlternatives);
