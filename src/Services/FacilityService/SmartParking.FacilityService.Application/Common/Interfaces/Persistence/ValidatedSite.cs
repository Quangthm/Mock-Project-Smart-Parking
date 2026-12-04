namespace SmartParking.FacilityService.Application.Common.Interfaces.Persistence;

public sealed record ValidatedSite(Guid Id, Guid TenantId,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? AdditionalSiteLotType = null);
