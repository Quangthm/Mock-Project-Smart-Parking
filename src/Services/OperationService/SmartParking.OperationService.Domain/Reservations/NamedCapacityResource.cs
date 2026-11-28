namespace SmartParking.OperationService.Domain.Reservations;

// Eligibility covers the supplied target or complete stay. A null decision means owner evidence is incomplete.
public sealed record NamedCapacityResource(Guid SlotId, IReadOnlyCollection<string> CompatibleCategories,
    bool? Eligible = true, bool FixedBackup = false);
