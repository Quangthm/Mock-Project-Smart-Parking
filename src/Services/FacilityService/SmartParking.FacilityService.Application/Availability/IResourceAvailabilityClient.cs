namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Client port for Operations' private .3b resource availability endpoint.
/// </summary>
public interface IResourceAvailabilityClient
{
    bool IsEnabled { get; }

    Task<ResourceAvailabilityReadResult> ReadAsync(
        ResourceAvailabilityReadRequest request,
        CancellationToken cancellationToken);
}
