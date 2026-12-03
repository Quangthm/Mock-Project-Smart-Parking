using MediatR;
using SmartParking.OperationService.Domain.Reservations;
using System.Security.Cryptography;
using System.Text.Json;
using System.Globalization;
using System.Text;

namespace SmartParking.OperationService.Application.Discovery;

public sealed class ParkingSearchHandler(IDiscoveryOwners owners, IDiscoveryCursors cursors,
    TimeProvider clock, DiscoveryPolicy policy, IDiscoveryCapacityBatchReader capacity) : IRequestHandler<SearchParking, SearchPage>
{
    private const int MaxCataloguePageSize = 100;
    private const int MaxCatalogueCursorLength = 2048;
    private const int MaxPageSize = 50;
    private const int MaxRadiusKm = 50;
    private const int MaxKeywordLength = 100;
    private static readonly TimeSpan MaxSearchStay = TimeSpan.FromDays(1);
    private static readonly TimeSpan MaxSearchAdvance = TimeSpan.FromDays(7);
    private const int MaxCatalogueSites = 1000;

    public async Task<SearchPage> Handle(SearchParking request, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        Validate(request.Filter, at);
        var filter = request.Filter with { Keyword = Normalize(request.Filter.Keyword) };
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(filter)));
        var after = request.Cursor is null ? null : cursors.Decode(request.Cursor);
        if (after is not null)
        {
            if (after.FilterHash != hash || after.Sort != filter.Sort ||
                (filter.Sort == "distance" ? after.Primary is not null || after.RankingDigest is not null :
                    after.RankingDigest is null || after.RankingDigest.Length != 64))
                throw new DiscoveryFailure(400, "INVALID_CURSOR");
            if (after.Anchor > at + policy.Skew || after.Anchor == default || !double.IsFinite(after.Distance) ||
                after.Distance < 0 || after.SiteId == Guid.Empty || string.IsNullOrWhiteSpace(after.CatalogueVersion))
                throw new DiscoveryFailure(400, "INVALID_CURSOR");
            if (at >= after.Anchor.AddMinutes(5)) throw new DiscoveryFailure(409, "CURSOR_EXPIRED");
        }
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(DiscoveryPolicy.Deadline);
        try
        {
            return await Assemble(filter, hash, after, at, deadline.Token);
        }
        catch (System.Data.Common.DbException) when (!ct.IsCancellationRequested)
        {
            if (deadline.IsCancellationRequested) throw new DiscoveryFailure(504, "DEPENDENCY_TIMEOUT");
            throw DiscoveryFailure.Unavailable();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new DiscoveryFailure(504, "DEPENDENCY_TIMEOUT");
        }
    }

    private async Task<SearchPage> Assemble(SearchFilter filter, string hash, DiscoveryCursor? after,
        DateTimeOffset at, CancellationToken ct)
    {
        var candidates = new List<DiscoverySite>();
        var oldestCataloguePage = DateTimeOffset.MaxValue;
        var continuations = new HashSet<string>();
        string? cursor = null, version = after?.CatalogueVersion;
        Guid? previous = null;
        do
        {
            ct.ThrowIfCancellationRequested();
            var page = await owners.Sites(filter, cursor, ct);
            if (!Fresh(page.AsOf, clock.GetUtcNow()) || string.IsNullOrWhiteSpace(page.CatalogueVersion)
                || page.CatalogueVersion.Length > 256 || page.Items is null || page.Items.Length > MaxCataloguePageSize)
                throw DiscoveryFailure.Unavailable();
            if (page.AsOf < oldestCataloguePage) oldestCataloguePage = page.AsOf;
            version ??= page.CatalogueVersion;
            if (version != page.CatalogueVersion) throw DiscoveryFailure.Changed();
            foreach (var site in page.Items)
            {
                CheckSite(site, clock.GetUtcNow());
                if (previous is Guid last && site.SiteId.CompareTo(last) <= 0) throw DiscoveryFailure.Unavailable();
                previous = site.SiteId;
                candidates.Add(site);
            }
            cursor = page.NextCursor;
            if (candidates.Count > MaxCatalogueSites || cursor is not null &&
                (string.IsNullOrWhiteSpace(cursor) || cursor.Length > MaxCatalogueCursorLength || !continuations.Add(cursor)
                 || page.Items.Length == 0 || candidates.Count >= MaxCatalogueSites))
                throw DiscoveryFailure.Unavailable();
        } while (cursor is not null);

        if (filter.Keyword is not null)
            candidates = candidates.Where(site => Normalize(site.Name)?.Contains(filter.Keyword, StringComparison.Ordinal) == true).ToList();
        var registeredSlots = new HashSet<Guid>();
        var facilityTimes = new Dictionary<Guid, DateTimeOffset>();
        var ranked = new List<(ParkingSummary Row, FacilityWindow? Window, DateTimeOffset PriceBatchAsOf)>();
        foreach (var batch in candidates.Chunk(DiscoveryCapacityScope.MaxSitesPerBatch))
        {
            ct.ThrowIfCancellationRequested();
            var catalogueCheckedAt = clock.GetUtcNow();
            var requested = batch.Where(site => filter.VehicleType == "CAR" &&
                site.SupportedVehicleTypes.Contains("CAR") && !Closed(site.ServiceWindow, filter, at, catalogueCheckedAt)).ToArray();
            var tenants = new Dictionary<Guid, Guid>();
            var counts = await ReadAvailability(requested, filter, at, facilityTimes, registeredSlots, tenants, ct);
            var missing = batch.Where(s => !tenants.ContainsKey(s.SiteId)).Select(s => s.SiteId).ToArray();
            if (missing.Length > 0)
            {
                var local = await capacity.ReadActiveTenantsAsync(missing, ct);
                foreach (var id in missing)
                {
                    if (!local.TryGetValue(id, out var tenant) || tenant == Guid.Empty) throw DiscoveryFailure.Unavailable();
                    tenants.Add(id, tenant);
                }
            }
            var prices = await owners.Prices(batch.Select(s => new PricingSiteScope(s.SiteId, tenants[s.SiteId])).ToArray(), filter, at, ct);
            if (prices.AsOf == default || prices.Items is null || prices.Items.Length != batch.Length)
                throw DiscoveryFailure.Unavailable();
            var byId = new Dictionary<Guid, SitePrice>();
            foreach (var item in prices.Items)
                if (item is null || !byId.TryAdd(item.SiteId, item)) throw DiscoveryFailure.Unavailable();
            foreach (var site in batch)
            {
                if (!byId.TryGetValue(site.SiteId, out var row)) throw DiscoveryFailure.Unavailable();
                var summary = Project(site, row, prices.AsOf, filter, at, catalogueCheckedAt, counts.GetValueOrDefault(site.SiteId));
                if (!site.SupportedVehicleTypes.Contains(filter.VehicleType) ||
                    filter.LotType is not null && filter.LotType != site.LotType ||
                    summary.DistanceMeters > filter.RadiusKm * 1000 ||
                    filter.AvailableOnly && !HasPositiveAvailability(summary) ||
                    filter.MinTotalVnd is long min && !(summary.Price?.AmountVnd >= min) ||
                    filter.MaxTotalVnd is long max && !(summary.Price?.AmountVnd <= max)) continue;
                ranked.Add((summary, site.ServiceWindow, prices.AsOf));
            }
        }
        ct.ThrowIfCancellationRequested();
        var deliveredAt = clock.GetUtcNow();
        if (!Fresh(oldestCataloguePage, deliveredAt)) throw DiscoveryFailure.Unavailable();
        foreach (var site in candidates) CheckSite(site, deliveredAt);
        var delivered = ranked.Select(item => AtDelivery(item.Row, item.Window, filter, deliveredAt,
                facilityTimes.GetValueOrDefault(item.Row.SiteId), item.PriceBatchAsOf))
            .Where(row => (!filter.AvailableOnly || HasPositiveAvailability(row)) &&
                (filter.MinTotalVnd is null || row.Price?.AmountVnd >= filter.MinTotalVnd) &&
                (filter.MaxTotalVnd is null || row.Price?.AmountVnd <= filter.MaxTotalVnd)).ToArray();
        long? Primary(ParkingSummary row) => filter.Sort switch
        {
            "price" => row.Price?.AmountVnd,
            "availability" => row.Availability.ConfirmedCount,
            _ => null
        };
        var ordered = filter.Sort switch
        {
            "price" => delivered.OrderBy(row => Primary(row) is null).ThenBy(row => Primary(row))
                .ThenBy(row => row.DistanceMeters).ThenBy(row => row.SiteId).ToArray(),
            "availability" => delivered.OrderBy(row => Primary(row) is null).ThenByDescending(row => Primary(row))
                .ThenBy(row => row.DistanceMeters).ThenBy(row => row.SiteId).ToArray(),
            _ => delivered.OrderBy(row => row.DistanceMeters).ThenBy(row => row.SiteId).ToArray()
        };
        var digest = filter.Sort switch
        {
            "availability" => Digest(ordered.Select(row => new { row.SiteId, Rank = Primary(row), row.DistanceMeters, row.Availability.CountQuality })),
            "price" => Digest(ordered.Select(row => new { row.SiteId, Rank = Primary(row), row.DistanceMeters })),
            _ => null
        };
        if (after is not null && digest != after.RankingDigest) throw DiscoveryFailure.Changed();
        var remaining = after is null ? ordered : filter.Sort == "distance"
            ? ordered.Where(row => row.DistanceMeters > after.Distance ||
                row.DistanceMeters == after.Distance && row.SiteId.CompareTo(after.SiteId) > 0).ToArray()
            : ordered.SkipWhile(row => row.SiteId != after.SiteId).Skip(1).ToArray();
        if (after is not null && filter.Sort != "distance" &&
            !ordered.Any(row => row.SiteId == after.SiteId && row.DistanceMeters == after.Distance &&
                Primary(row) == after.Primary)) throw DiscoveryFailure.Changed();
        var rows = remaining.Take(filter.Limit + 1).ToArray();
        var items = rows.Take(filter.Limit).ToArray();
        var next = rows.Length > filter.Limit ? cursors.Encode(new(hash, version!, after?.Anchor ?? at,
            items[^1].DistanceMeters, items[^1].SiteId, filter.Sort, Primary(items[^1]), digest)) : null;
        return new(items, next, deliveredAt);
    }

    private static bool HasPositiveAvailability(ParkingSummary row) =>
        row.FieldStatus.Availability.Freshness == "fresh" && row.Availability.ConfirmedCount > 0;

    private static string Digest<T>(IEnumerable<T> rows) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(rows)));

    private async Task<Dictionary<Guid, Availability>> ReadAvailability(DiscoverySite[] requested, SearchFilter filter,
        DateTimeOffset at, Dictionary<Guid, DateTimeOffset> facilityTimes, HashSet<Guid> registeredSlots, Dictionary<Guid, Guid> tenants, CancellationToken ct)
    {
        var counts = new Dictionary<Guid, Availability>();
        if (requested.Length > 0)
        {
            var evidence = await owners.Candidates(requested, filter, at, ct);
            var scopes = new List<DiscoveryCapacityScope>(requested.Length);
            var kind = filter.StartAt is null ? "current" : "interval";
            var slotsInBatch = 0;
            if (evidence.AsOf == default || evidence.At != at || evidence.StartAt != filter.StartAt ||
                evidence.EndAt != filter.EndAt || evidence.Items?.Length != requested.Length)
                throw DiscoveryFailure.Unavailable();
            foreach (var (site, item) in requested.Zip(evidence.Items))
            {
                if (item is null || item.SiteId != site.SiteId || item.TenantId == Guid.Empty ||
                    !Guid.TryParse(site.ConfigurationVersion, out var version) || version != item.ConfigurationVersion ||
                    item.Slots is null) throw DiscoveryFailure.Unavailable();
                if (Fresh(evidence.AsOf, clock.GetUtcNow())) tenants.Add(site.SiteId, item.TenantId);
                foreach (var slot in item.Slots)
                    if (slot is null || slot.SlotId == Guid.Empty || !registeredSlots.Add(slot.SlotId) || ++slotsInBatch > DiscoveryCapacityScope.MaxRegisteredIdsPerBatch ||
                        slot.SlotUpdatedAt == default || slot.PhysicalState is not ("AVAILABLE" or "OCCUPIED" or "UNKNOWN" or "MAINTENANCE" or "UNAVAILABLE") ||
                        slot.Outcome is not ("ELIGIBLE" or "INELIGIBLE" or "DEPENDENCY_UNAVAILABLE") ||
                        slot.Outcome == "DEPENDENCY_UNAVAILABLE" && item.Complete ||
                        slot.Outcome == "ELIGIBLE" && slot.PhysicalState is not ("AVAILABLE" or "OCCUPIED"))
                        throw DiscoveryFailure.Unavailable();
                facilityTimes.Add(site.SiteId, evidence.AsOf);
                var fresh = Fresh(evidence.AsOf, clock.GetUtcNow());
                if (!item.Complete || !fresh)
                {
                    counts.Add(site.SiteId, Availability.Unknown(kind, null, fresh ? "unknown" : "stale"));
                    continue;
                }
                var eligible = item.Slots.Where(s => s.Outcome == "ELIGIBLE").ToArray();
                scopes.Add(new(item.TenantId, site.SiteId, version, evidence.AsOf,
                    eligible.Select(s => new NamedCapacityResource(s.SlotId, ["CAR"], true, filter.StartAt.HasValue ? true : null)).ToArray(),
                    PointStockComplete: filter.StartAt is null, StayStockComplete: filter.StartAt.HasValue));
            }
            if (scopes.Count == 0) return counts;
            var stay = filter.StartAt is { } start ? new ReservationInterval(start, filter.EndAt!.Value) : null;
            var reads = await capacity.ReadAsync(scopes, "CAR", null, stay, ct);
            if (reads.Count != scopes.Count) throw DiscoveryFailure.Unavailable();
            foreach (var (scope, read) in scopes.Zip(reads))
            {
                if (read.SiteId != scope.SiteId || read.TenantId != scope.TenantId ||
                    read.ConfigurationVersion != scope.ConfigurationVersion || read.FacilityObservedAt != scope.FacilityObservedAt ||
                    read.EvaluatedAt == default) throw DiscoveryFailure.Unavailable();
                var measure = stay is null ? read.Calculation?.W : read.Calculation?.B;
                var now = clock.GetUtcNow();
                var fresh = Fresh(read.FacilityObservedAt, now) && Fresh(read.EvaluatedAt, now);
                counts.Add(scope.SiteId, fresh ? Availability.FromMeasure(kind, measure, read.EvaluatedAt)
                    : Availability.Unknown(kind, read.EvaluatedAt, "stale"));
            }
        }
        return counts;
    }

    private bool Closed(FacilityWindow? window, SearchFilter f, DateTimeOffset at, DateTimeOffset observedAt) =>
        window?.State == "closed" && Fresh(window.AsOf, observedAt) &&
            (f.StartAt is null ? window.From <= at && at < window.To : window.From < f.EndAt && f.StartAt < window.To);

    private bool Fresh(DateTimeOffset stamp, DateTimeOffset now) =>
        stamp != default && now - stamp <= policy.MaxAge && stamp - now <= policy.Skew;

    private ParkingSummary AtDelivery(ParkingSummary row, FacilityWindow? window, SearchFilter filter,
        DateTimeOffset now, DateTimeOffset candidateTime, DateTimeOffset priceBatchAsOf)
    {
        if (row.Price is not null && (!Fresh(row.Price.AsOf, now) || !Fresh(priceBatchAsOf, now)))
            row = row with { Price = null, FieldStatus = row.FieldStatus with { Price = new("stale", "stale") } };
        var value = row.Availability;
        var operations = row.SourceAsOf.Operations;
        if (Closed(window, filter, now, now))
        {
            value = Availability.Closed(value.Kind, window!.AsOf);
            operations = null;
        }
        else if (value.Reason == "closed" || window is not null && !Fresh(window.AsOf, now) ||
            candidateTime != default && !Fresh(candidateTime, now) || operations is { } evaluatedAt && !Fresh(evaluatedAt, now))
        {
            value = Availability.Unknown(value.Kind, value.AsOf, "stale");
        }
        return row with { Availability = value, SourceAsOf = row.SourceAsOf with { Operations = operations },
            FieldStatus = row.FieldStatus with { Availability = value.Status } };
    }

    private void CheckSite(DiscoverySite? site, DateTimeOffset now)
    {
        if (site is null || site.SiteId == Guid.Empty || string.IsNullOrWhiteSpace(site.Name) || site.Name.Length > 255
            || string.IsNullOrWhiteSpace(site.Address) || site.Address.Length > 2000 || !Coordinates(site.Latitude, site.Longitude)
            || site.LotType is not ("outdoor" or "basement" or "multi_storey")
            || site.SupportedVehicleTypes is not { Length: > 0 and <= 2 } categories
            || categories.Any(t => t is not ("CAR" or "MOTORCYCLE")) || categories.Distinct().Count() != categories.Length
            || string.IsNullOrWhiteSpace(site.ConfigurationVersion) || site.ConfigurationVersion.Length > 256
            || !Fresh(site.AsOf, now)) throw DiscoveryFailure.Unavailable();
        if (site.ServiceWindow is { } w && (w.From == default || w.To <= w.From || w.AsOf == default ||
            w.State is not ("open" or "closed"))) throw DiscoveryFailure.Unavailable();
    }

    private ParkingSummary Project(DiscoverySite site, SitePrice row, DateTimeOffset batchAsOf, SearchFilter f,
        DateTimeOffset at, DateTimeOffset catalogueCheckedAt, Availability? calculated)
    {
        var now = clock.GetUtcNow();
        CheckSite(site, now);
        var price = row.Price;
        if (price is not null && (row.Reason is not null || price.Kind != (f.StartAt is null ? "tariff" : "estimate")
            || price.AmountVnd < 0 || price.PolicyVersion < 1 || price.AsOf == default ||
            price.BillingUnit != (f.StartAt is null ? "hour" : "total"))
            || price is null && row.Reason is not ("not_configured" or "not_supported")) throw DiscoveryFailure.Unavailable();
        var priceTime = price?.AsOf ?? batchAsOf;
        var priceStatus = !Fresh(priceTime, now) || !Fresh(batchAsOf, now) ? new FieldState("stale", "stale")
            : price is null ? new("unknown", row.Reason) : new("fresh", null);
        var window = site.ServiceWindow;
        var kind = f.StartAt is null ? "current" : "interval";
        var availability = Closed(window, f, at, catalogueCheckedAt) ? Availability.Closed(kind, window!.AsOf)
            : window is not null && !Fresh(window.AsOf, catalogueCheckedAt) ? Availability.Unknown(kind, null, "stale")
            : calculated ?? Availability.Unknown(kind, null, "unknown");
        return new(site.SiteId, site.Name, site.Address, site.Latitude, site.Longitude, site.LotType,
            site.SupportedVehicleTypes, Distance(f.Lat, f.Lon, site.Latitude, site.Longitude),
            availability, priceStatus.Freshness == "fresh" ? price : null,
            new(site.AsOf, availability.Reason == "closed" ? null : availability.AsOf, priceTime),
            new(new("fresh", null), availability.Status, priceStatus));
    }

    private static bool Coordinates(double lat, double lon) =>
        double.IsFinite(lat) && lat is >= -90 and <= 90 && double.IsFinite(lon) && lon is >= -180 and <= 180;
    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var decomposed = value.Trim().Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var result = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                result.Append(char.ToLowerInvariant(character));
        return result.ToString().Normalize(NormalizationForm.FormC);
    }
    private static double Distance(double lat1, double lon1, double lat2, double lon2)
    {
        const double rad = Math.PI / 180;
        var dy = (lat2 - lat1) * rad;
        var dx = Math.IEEERemainder(lon2 - lon1, 360) * rad;
        var a = Math.Pow(Math.Sin(dy / 2), 2) + Math.Cos(lat1 * rad) * Math.Cos(lat2 * rad) * Math.Pow(Math.Sin(dx / 2), 2);
        return 6371000 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
    }

    private static void Validate(SearchFilter f, DateTimeOffset now)
    {
        if (!Coordinates(f.Lat, f.Lon) || !double.IsFinite(f.RadiusKm) || f.RadiusKm is <= 0 or > MaxRadiusKm ||
            f.VehicleType is not ("CAR" or "MOTORCYCLE") || f.LotType is not (null or "outdoor" or "basement" or "multi_storey") ||
            f.TimeZone != "Asia/Ho_Chi_Minh" || f.Limit is < 1 or > MaxPageSize ||
            f.StartAt.HasValue != f.EndAt.HasValue || f.StartAt.HasValue &&
                (f.EndAt <= f.StartAt || f.EndAt - f.StartAt > MaxSearchStay || f.StartAt - now > MaxSearchAdvance) ||
            f.Keyword?.Trim().Length > MaxKeywordLength || f.Sort is not ("distance" or "price" or "availability") ||
            f.MinTotalVnd is < 0 || f.MaxTotalVnd is < 0 || f.MinTotalVnd > f.MaxTotalVnd ||
            f.StartAt is null && (f.MinTotalVnd is not null || f.MaxTotalVnd is not null))
            throw DiscoveryFailure.Invalid();
    }
}
