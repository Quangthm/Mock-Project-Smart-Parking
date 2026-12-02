namespace SmartParking.OperationService.Domain.Reservations;

public readonly record struct ResourceOccupationObservation(Guid SlotId, bool? ActuallyOccupied, bool? OccupiedAtTarget);
