namespace SmartParking.OperationService.Domain.Reservations;

// Raised when activating a platform revision would make an intersecting, already-published
// site policy (or one of its explicit overrides) incompatible with the new platform bounds.
public sealed class PolicyBoundsConflictException(Guid siteId, string policyKey, string message) : Exception(message)
{
    public Guid SiteId { get; } = siteId;
    public string PolicyKey { get; } = policyKey;
}
