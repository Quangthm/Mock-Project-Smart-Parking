using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.UserService.Tests;

internal sealed class SearchTestCapacity(SearchTestClock clock, string mode) : IDiscoveryCapacityBatchReader
{
    public List<Guid[]> TenantBatches { get; } = [];
    public Task<Dictionary<Guid, Guid>> ReadActiveTenantsAsync(Guid[] ids, CancellationToken ct)
    {
        TenantBatches.Add(ids);
        return Task.FromResult(mode == "missingTenant" ? new Dictionary<Guid, Guid>() : ids.ToDictionary(id => id, _ => TestTenant));
    }
    public Guid TestTenant { get; set; } = Guid.NewGuid();

    public Task<DiscoveryCapacityResult> ReadCurrentForGuardedScanAsync(DiscoveryCapacityScope scope, string plate, CancellationToken ct) =>
        throw new NotSupportedException("This fixture exercises discovery reads only.");
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool Cancelled;
    public int? CountOverride;
    public AvailabilityMeasure? MeasureOverride;
    public Dictionary<Guid, AvailabilityMeasure> Measures { get; } = [];
    public TimeSpan EvaluationAge;
    public List<int> BatchSizes { get; } = [];
    public IReadOnlyList<DiscoveryCapacityScope> LastScopes { get; private set; } = [];
    public async Task<IReadOnlyList<DiscoveryCapacityResult>> ReadAsync(IReadOnlyList<DiscoveryCapacityScope> sites,
        string category, DateTimeOffset? targetAt, ReservationInterval? stay, CancellationToken ct)
    {
        BatchSizes.Add(sites.Count);
        LastScopes = sites;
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
            var measure = Measures.GetValueOrDefault(site.SiteId) ?? MeasureOverride ?? AvailabilityMeasure.Known(count);
            var evaluatedAt = clock.Now - EvaluationAge;
            var target = new AvailabilityTarget(AvailabilityTarget.PurposeFor(targetAt, stay), category, evaluatedAt,
                stay?.Start ?? targetAt ?? evaluatedAt, null, stay, stay, stay is null ? null : true);
            return new DiscoveryCapacityResult(site.TenantId, site.SiteId, site.ConfigurationVersion, site.FacilityObservedAt,
                evaluatedAt, mode == "missingCalculation" ? null : new(target, [], true, AvailabilityMeasure.Known(site.Resources.Count),
                    stay is null ? measure : AvailabilityMeasure.Inapplicable,
                    stay is null ? AvailabilityMeasure.Inapplicable : measure));
        }).ToArray();
    }
}
