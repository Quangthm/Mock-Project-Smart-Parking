namespace SmartParking.OperationService.Domain.Reservations;

public sealed record NamedCapacityResource(Guid SlotId, IReadOnlyCollection<string> CompatibleCategories,
    bool? EligibleAtPoint, bool? EligibleThroughoutRequestedStay, bool? FixedBackup = false)
{
    internal bool? Eligibility(bool interval, bool wholeStay)
    {
        if (FixedBackup == true) return false;
        if (interval && EligibleAtPoint == false && EligibleThroughoutRequestedStay == true) return null;
        var eligible = EligibleAtPoint;
        if (wholeStay && eligible != false) eligible = EligibleThroughoutRequestedStay;
        else if (interval && eligible is null && EligibleThroughoutRequestedStay == true) eligible = true;
        if (eligible == false) return false;
        return FixedBackup == false && CompatibleCategories.Count == 1 ? eligible : null;
    }
}
