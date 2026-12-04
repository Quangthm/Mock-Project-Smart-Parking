namespace SmartParking.OperationService.Application.Discovery;

public sealed record DiscoveryPolicy(TimeSpan MaxAge, TimeSpan Skew)
{
    internal static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
}
