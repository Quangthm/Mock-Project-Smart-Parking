namespace SmartParking.OperationService.Domain.Reservations;

public sealed record AvailabilityCalculation(AvailabilityTarget Target, IReadOnlyList<ResourceAvailability> Resources,
    bool InventoryComplete, AvailabilityMeasure G, AvailabilityMeasure W, AvailabilityMeasure B)
{
    public IReadOnlyList<ResourceOccupationObservation> OccupationObservations { get; init; } = [];
    public int? GenerallyAvailableCount => G.Exact;
    public int? WalkInAdmissibleCount => W.Exact;
    public int? BookableCount => B.Exact;
}
