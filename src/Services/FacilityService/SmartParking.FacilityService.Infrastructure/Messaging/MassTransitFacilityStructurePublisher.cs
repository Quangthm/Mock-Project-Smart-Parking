using MassTransit;
using SmartParking.Contracts.Facility;
using SmartParking.FacilityService.Application.Common.Interfaces.Services;

namespace SmartParking.FacilityService.Infrastructure.Messaging;

/// <summary>
/// Publishes authoritative FacilityStructureChangedV1 facts through the MassTransit Bus Outbox.
/// </summary>
public sealed class MassTransitFacilityStructurePublisher(
    IPublishEndpoint publish) : IFacilityStructurePublisher
{
    public async Task StageChangedAsync(FacilityStructureChangedV1 message, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.SchemaVersion != FacilityStructureTopology.CurrentSchemaVersion)
            throw new ArgumentException($"SchemaVersion must be {FacilityStructureTopology.CurrentSchemaVersion}.", nameof(message));
        if (message.EventId == Guid.Empty)
            throw new ArgumentException("EventId must not be empty.", nameof(message));
        if (message.ChangeId == Guid.Empty)
            throw new ArgumentException("ChangeId must not be empty.", nameof(message));
        if (message.OperationId is { } opId && opId == Guid.Empty)
            throw new ArgumentException("OperationId must not be empty when provided.", nameof(message));
        if (message.TenantId == Guid.Empty)
            throw new ArgumentException("TenantId must not be empty.", nameof(message));
        if (message.SiteId == Guid.Empty)
            throw new ArgumentException("SiteId must not be empty.", nameof(message));
        if (!message.ResourceEvidenceComplete)
            throw new ArgumentException("ResourceEvidenceComplete must be true.", nameof(message));

        if (message.ConfigurationVersionAfter is null)
        {
            if (string.IsNullOrWhiteSpace(message.ConfigurationAfterNullReason))
                throw new ArgumentException("ConfigurationAfterNullReason must be provided when ConfigurationVersionAfter is null.", nameof(message));
        }
        else if (message.ConfigurationAfterNullReason is not null)
        {
            throw new ArgumentException("ConfigurationAfterNullReason must be null when ConfigurationVersionAfter is set.", nameof(message));
        }

        if (message.Resources is null)
            throw new ArgumentException("Resources must not be null.", nameof(message));
        if (message.RemovedUnitIds is null)
            throw new ArgumentException("RemovedUnitIds must not be null.", nameof(message));
        if (message.RestrictionEventIds is null)
            throw new ArgumentException("RestrictionEventIds must not be null.", nameof(message));

        foreach (var resource in message.Resources)
        {
            if (resource is null)
                throw new ArgumentException("Resources must not contain null items.", nameof(message));
            if (resource.SlotId == Guid.Empty)
                throw new ArgumentException("Resource SlotId must not be empty.", nameof(message));
            if (resource.UnitId == Guid.Empty)
                throw new ArgumentException("Resource UnitId must not be empty.", nameof(message));
            if (resource.Action is not ("ADDED" or "UPDATED" or "MOVED" or "REMOVED" or "RESTORED"))
                throw new ArgumentException($"Unsupported resource action '{resource.Action}'.", nameof(message));
            if (resource.RegisteredCategory is not ("CAR" or "MOTORCYCLE" or "OVERSIZED"))
                throw new ArgumentException($"Unsupported registered category '{resource.RegisteredCategory}'.", nameof(message));
            if (string.IsNullOrWhiteSpace(resource.AdministrativeState))
                throw new ArgumentException("Resource AdministrativeState must not be empty.", nameof(message));
            if (resource.Removed != (resource.Action == "REMOVED"))
                throw new ArgumentException("Resource Removed flag must match Action == REMOVED.", nameof(message));
        }

        ValidateUniqueNonEmptyIds(message.RemovedUnitIds, nameof(message.RemovedUnitIds));
        ValidateUniqueNonEmptyIds(message.RestrictionEventIds, nameof(message.RestrictionEventIds));

        await publish.Publish(message, ct);
    }

    private static void ValidateUniqueNonEmptyIds(IReadOnlyList<Guid> ids, string paramName)
    {
        var seen = new HashSet<Guid>();
        foreach (var id in ids)
        {
            if (id == Guid.Empty)
                throw new ArgumentException($"{paramName} must not contain empty GUIDs.", paramName);
            if (!seen.Add(id))
                throw new ArgumentException($"{paramName} must not contain duplicate GUIDs.", paramName);
        }
    }
}
