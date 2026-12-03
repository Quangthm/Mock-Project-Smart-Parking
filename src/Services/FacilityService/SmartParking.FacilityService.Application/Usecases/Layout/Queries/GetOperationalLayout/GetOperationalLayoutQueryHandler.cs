using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.FacilityService.Application.Availability;
using SmartParking.FacilityService.Application.Common.Security;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Application.Usecases.Layout.Queries.GetOperationalLayout;

public sealed class GetOperationalLayoutQueryHandler(
    ILayoutCallerResolver callerResolver,
    IOperationalLayoutReader operationalLayouts,
    ILogger<GetOperationalLayoutQueryHandler> logger,
    IResourceAvailabilityClient? resourceAvailabilityClient = null,
    IModelMappingIdentityResolver? modelMappingIdentityResolver = null)
    : IRequestHandler<GetOperationalLayoutQuery, OperationalLayoutProjectionDto>
{
    public async Task<OperationalLayoutProjectionDto> Handle(GetOperationalLayoutQuery request, CancellationToken ct)
    {
        logger.LogInformation("Reading operational layout for site {SiteId} (VehicleType: {VehicleType}, Floor: {Floor})",
            request.SiteId, request.VehicleType, request.Floor);

        var caller = await callerResolver.ResolveAsync(request.SiteId, ct);
        var visibility = caller.IsSiteTelemetryGranted
            ? LayoutVisibility.Telemetry
            : LayoutVisibility.Sanitized;
        var isPrivateAvailabilityAuthorized =
            caller.Kind == LayoutCallerKind.Operator &&
            caller.IsSiteTelemetryGranted &&
            caller.TenantIds.Count == 1 &&
            caller.TenantIds[0] != Guid.Empty;
        var scope = ScopeFor(caller);

        // This read path never takes an edit hold or a ReservationService snapshot; the
        // reader closes its RepeatableRead transaction before returning.
        OperationalLayoutReadResult result;
        try
        {
            result = await operationalLayouts.ReadAsync(scope, request.SiteId, request.VehicleType, request.Floor, ct);
        }
        catch (StructureException error) when (
            caller.Kind == LayoutCallerKind.Owner &&
            caller.TenantIds.Count > 0 &&
            error.Code == "SITE_NOT_FOUND")
        {
            // An owner scoped to another tenant still gets the sanitized public view.
            result = await operationalLayouts.ReadAsync(
                new LayoutReadScope(null, false), request.SiteId, request.VehicleType, request.Floor, ct);
            visibility = LayoutVisibility.Sanitized;
        }

        var layout = result.Layout;
        if (isPrivateAvailabilityAuthorized && resourceAvailabilityClient is { IsEnabled: true })
        {
            layout = await ComposePrivateAvailabilityAsync(
                layout,
                caller.TenantIds[0],
                request.SiteId,
                resourceAvailabilityClient,
                modelMappingIdentityResolver,
                ct);
        }

        // Single choke point: this is the only projection return and it is always redacted.
        return OperationalLayoutRedaction.Apply(
            layout,
            visibility,
            result.MaskedReservedCount,
            result.MaskedZoneReservedCounts,
            allowPrivateAvailability: isPrivateAvailabilityAuthorized);
    }

    private static async Task<OperationalLayoutProjectionDto> ComposePrivateAvailabilityAsync(
        OperationalLayoutProjectionDto layout,
        Guid tenantId,
        Guid siteId,
        IResourceAvailabilityClient client,
        IModelMappingIdentityResolver? identityResolver,
        CancellationToken ct)
    {
        var viewGeneration = Guid.NewGuid().ToString("N");
        var snapshot = layout.StructuralSnapshot;
        if (snapshot is null ||
            snapshot.TenantId != tenantId ||
            snapshot.SiteId != siteId ||
            snapshot.ConfigurationVersion is not { } configurationVersion ||
            configurationVersion == Guid.Empty ||
            identityResolver is null)
        {
            return OperationalLayoutPrivateAvailabilityComposer.ComposeUnknown(
                layout,
                null,
                viewGeneration,
                "IDENTITY_UNRESOLVED");
        }

        var identity = identityResolver.Resolve(new ModelMappingIdentityInput(
            snapshot.ModelFileName,
            configurationVersion,
            snapshot.RegisteredMappings));

        if (identity is null)
        {
            return OperationalLayoutPrivateAvailabilityComposer.ComposeUnknown(
                layout,
                null,
                viewGeneration,
                "IDENTITY_UNRESOLVED");
        }

        var binding = new ResourceAvailabilityBinding(
            snapshot.TenantId,
            snapshot.SiteId,
            configurationVersion,
            identity.ModelAssetRevision,
            identity.RegisteredMappingRevision,
            "CAR",
            ResourceAvailabilityEvaluation.Current());

        var readRequest = new ResourceAvailabilityReadRequest(
            binding,
            snapshot.StructuralObservedAt,
            new RegisteredAvailabilityPopulation(
                snapshot.RegisteredPointComplete,
                StayComplete: false,
                snapshot.RegisteredResources),
            new VisibleAvailabilityPopulation(
                snapshot.VisibleComplete,
                snapshot.VisibleResources));

        var availabilityResult = await client.ReadAsync(readRequest, ct);

        return OperationalLayoutPrivateAvailabilityComposer.Compose(
            layout,
            binding,
            viewGeneration,
            viewGeneration,
            availabilityResult);
    }

    private static LayoutReadScope ScopeFor(LayoutCaller caller) => caller.Kind switch
    {
        LayoutCallerKind.Admin => new(null, true),
        LayoutCallerKind.Owner when caller.TenantIds.Count > 0 => new(caller.TenantIds, true),
        LayoutCallerKind.Owner => new(null, false),
        LayoutCallerKind.Operator when caller.IsSiteTelemetryGranted && caller.TenantIds.Count > 0
            => new(caller.TenantIds, true),
        _ => new(null, false)
    };
}
