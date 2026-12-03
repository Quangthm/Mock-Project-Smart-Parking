namespace SmartParking.Contracts.Facility;

public sealed record FacilityStructureChangedV1(
    int SchemaVersion,
    Guid EventId,
    Guid ChangeId,
    Guid? OperationId,
    Guid TenantId,
    Guid SiteId,
    DateTimeOffset OccurredAtUtc,
    Guid? ConfigurationVersionBefore,
    Guid? ConfigurationVersionAfter,
    string? ConfigurationAfterNullReason,
    IReadOnlyList<FacilityStructureResourceChangeV1> Resources,
    IReadOnlyList<Guid> RemovedUnitIds,
    IReadOnlyList<Guid> RestrictionEventIds,
    bool ResourceEvidenceComplete);
