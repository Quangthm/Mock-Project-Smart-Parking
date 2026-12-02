using MediatR;

namespace SmartParking.FacilityService.Application.Discovery;

public sealed record ReadDiscoverySlotCandidatesQuery(DiscoverySiteRequest[] Sites, string VehicleType,
    DateTimeOffset At = default, DateTimeOffset? StartAt = null, DateTimeOffset? EndAt = null, string? Purpose = null) : IRequest<DiscoveryCandidateBatch>;
