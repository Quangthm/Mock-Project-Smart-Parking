namespace SmartParking.OperationService.Application.Discovery;

// Facility structural eligibility is for the declared category at the requested point or stay.
// Null evidence is indeterminate. An excluded or indeterminate visible ID need not have a calculated row.
public sealed record DiscoveryVisibleResource(Guid SlotId, string? VehicleType, bool? Eligible, bool? FixedBackup);
