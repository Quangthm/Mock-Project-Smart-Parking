namespace SmartParking.OperationService.Infrastructure.Clients;

public sealed class DiscoveryOrigins(Uri? facility, Uri? payment)
{
    public Uri? Facility { get; } = facility;
    public Uri? Payment { get; } = payment;
}
