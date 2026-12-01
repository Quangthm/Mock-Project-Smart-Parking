using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.UserService.Tests;

internal sealed class SearchTestCapacity(SearchTestClock clock, string mode) : IDiscoveryCapacityBatchReader
{
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool Cancelled;
    public int? CountOverride;
    public AvailabilityMeasure? MeasureOverride;
    public List<int> BatchSizes { get; } = [];
    public async Task<IReadOnlyList<DiscoveryCapacityResult>> ReadAsync(IReadOnlyList<DiscoveryCapacityScope> sites,
        string category, DateTimeOffset? targetAt, ReservationInterval? stay, CancellationToken ct)
    {
        BatchSizes.Add(sites.Count);
        ct.ThrowIfCancellationRequested();
        if (mode == "stall")
        {
            Entered.TrySetResult();
            try { await Task.Delay(Timeout.InfiniteTimeSpan, ct); }
            finally { Cancelled = ct.IsCancellationRequested; }
        }
        Assert.Equal("CAR", category);
        return sites.Select(site =>
        {
            Assert.NotEqual(Guid.Empty, site.TenantId);
            var count = CountOverride ?? (mode == "full" ? 0 : stay is null ? Math.Max(0, site.Resources.Count - 1) : site.Resources.Count);
            Assert.Equal(stay is null, site.PointStockComplete);
            Assert.Equal(stay is not null, site.StayStockComplete);
            var measure = MeasureOverride ?? AvailabilityMeasure.Known(count);
            var target = new AvailabilityTarget(AvailabilityTarget.PurposeFor(targetAt, stay), category, clock.Now,
                stay?.Start ?? targetAt ?? clock.Now, null, stay, stay, stay is null ? null : true);
            return new DiscoveryCapacityResult(site.TenantId, site.SiteId, site.ConfigurationVersion, site.FacilityObservedAt,
                clock.Now, new(target, [], true, AvailabilityMeasure.Known(site.Resources.Count),
                    stay is null ? measure : AvailabilityMeasure.Inapplicable,
                    stay is null ? AvailabilityMeasure.Inapplicable : measure));
        }).ToArray();
    }
}
