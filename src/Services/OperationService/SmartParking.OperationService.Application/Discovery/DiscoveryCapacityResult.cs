using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

public sealed record DiscoveryCapacityResult(Guid TenantId, Guid SiteId, Guid ConfigurationVersion,
    DateTimeOffset FacilityObservedAt, DateTimeOffset EvaluatedAt, AvailabilityCalculation? Calculation);
