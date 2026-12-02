namespace SmartParking.OperationService.Domain.Reservations;

public sealed record CapacityDemand(Guid Id, Guid? Slot, DateTimeOffset Start, DateTimeOffset End,
    bool CountsQuota = true, string Category = "CAR", IReadOnlyList<CapacityAllocation>? Allocations = null,
    Guid? TargetSlot = null, string Status = "CONFIRMED", TimeSpan? AcceptedProtection = null,
    DateTimeOffset? HoldExpiresAt = null, DateTimeOffset? CreatedAt = null)
{
    public bool ConfirmedEntitlement => Status is "CONFIRMED" or "ALLOCATED" or "PARKING";

    // Compare the distance to start to avoid subtracting an untrusted duration from a timestamp.
    internal bool? AdvanceProtectionAt(DateTimeOffset at)
    {
        if (!ConfirmedEntitlement || at >= Start) return false;
        return AcceptedProtection is { } window && window >= TimeSpan.Zero ? Start - at <= window : null;
    }

    internal bool? LiveAtDecision(DateTimeOffset evaluatedAt)
    {
        if (Status != "PENDING_PAYMENT") return ConfirmedEntitlement;
        if (HoldExpiresAt is not { } deadline || deadline == default || deadline > Start || deadline <= CreatedAt)
            return null;
        return evaluatedAt < deadline;
    }

    public Guid? EffectiveSlot => Slot ?? TargetSlot;
}
