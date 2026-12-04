using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

public sealed record Availability(string Kind, int? AvailableCount, int? MinimumAvailableCount,
    string CountQuality, DateTimeOffset? AsOf, string? Reason)
{
    internal int? ConfirmedCount => AvailableCount ?? MinimumAvailableCount;

    internal FieldState Status => ConfirmedCount.HasValue ? new("fresh", null)
        : Reason == "stale" ? new("stale", "stale") : new("unknown", "unknown");

    internal static Availability Unknown(string kind, DateTimeOffset? asOf, string reason) =>
        new(kind, null, null, "unknown", asOf, reason);

    internal static Availability Closed(string kind, DateTimeOffset observedAt) =>
        new(kind, 0, 0, "exact", observedAt, "closed");

    internal static Availability FromMeasure(string kind, AvailabilityMeasure? measure, DateTimeOffset evaluatedAt)
    {
        int? PublicCount(int? value) => kind == "current" && value < 0 ? 0 : value;
        return measure?.Quality switch
        {
            AvailabilityQuality.Exact => new(kind, PublicCount(measure.Exact), PublicCount(measure.Minimum),
                "exact", evaluatedAt, null),
            AvailabilityQuality.LowerBound => new(kind, null, PublicCount(measure.Minimum), "lowerBound", evaluatedAt, null),
            _ => Unknown(kind, evaluatedAt, "unknown")
        };
    }
}
