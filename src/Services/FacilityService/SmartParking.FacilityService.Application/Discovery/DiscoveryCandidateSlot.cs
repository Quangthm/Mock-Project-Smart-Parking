namespace SmartParking.FacilityService.Application.Discovery;

public sealed record DiscoveryCandidateSlot(Guid SlotId, string Outcome, string PhysicalState, DateTimeOffset SlotUpdatedAt)
{
    [System.Text.Json.Serialization.JsonIgnore] public bool? Eligible { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public bool FixedBackup { get; init; }
}
