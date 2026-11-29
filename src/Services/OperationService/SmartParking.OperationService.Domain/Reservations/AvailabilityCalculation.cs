namespace SmartParking.OperationService.Domain.Reservations;

public sealed record AvailabilityCalculation(AvailabilityTarget Target, IReadOnlyList<ResourceAvailability> Resources,
    bool InventoryComplete, int? GenerallyAvailableCount, int? BookableCount, int? WalkInAdmissibleCount);
