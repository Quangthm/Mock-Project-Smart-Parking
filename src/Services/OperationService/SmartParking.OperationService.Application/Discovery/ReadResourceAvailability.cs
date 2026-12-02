using MediatR;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

public sealed record ReadResourceAvailability(DiscoveryCapacityScope Scope, string ModelAssetRevision,
    string RegisteredMappingRevision, DateTimeOffset? TargetAt, ReservationInterval? Stay,
    TimeSpan InputMaxAge, TimeSpan PositiveSkew) : IRequest<DiscoveryCapacityResult>
{
    public const string Category = "CAR";
    public AvailabilityEvaluationPurpose Purpose => AvailabilityTarget.PurposeFor(TargetAt, Stay);
    public DateTimeOffset? SelectedPoint => Stay?.Start ?? TargetAt;
    public static readonly TimeSpan MaximumLookahead = TimeSpan.FromDays(7);
}
