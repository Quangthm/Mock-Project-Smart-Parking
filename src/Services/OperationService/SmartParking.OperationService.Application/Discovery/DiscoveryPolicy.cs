namespace SmartParking.OperationService.Application.Discovery;

public sealed record DiscoveryPolicy(bool Enabled, TimeSpan MaxAge, TimeSpan Skew)
{
    internal static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
}
