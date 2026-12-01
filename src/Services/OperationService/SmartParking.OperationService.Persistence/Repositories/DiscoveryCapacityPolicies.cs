using System.Text.Json;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Persistence.Repositories;

internal static class DiscoveryCapacityPolicies
{
    internal const string Projection = "OCCUPANCY_VALIDITY_TIMESPAN";
    private const string Protection = "RESERVATION_PROTECTION_WINDOW";
    private static readonly HashSet<string> WindowKeys =
        ["RESERVATION_MIN_DURATION", "RESERVATION_MAX_DURATION", "MAX_ADVANCE_BOOKING", "INTER_BOOKING_BUFFER"];

    internal static TimeSpan? Duration(OperationalPolicyRow? platform, OperationalPolicyRow? site, string key)
    {
        if (platform is null || site is null || platform.Version <= 0 || site.Version <= 0 ||
            platform.Id == Guid.Empty || site.Id == Guid.Empty) return null;
        try
        {
            HashSet<string> required = [key];
            var value = ReservationPolicyResolver.ResolveValue(key,
                ReservationPolicyRepository.ToRevision(platform, required), ReservationPolicyRepository.ToRevision(site, required));
            return TimeSpan.FromMinutes(value);
        }
        catch (Exception error) when (error is JsonException or OverflowException or ReservationPolicyUnavailableException)
        {
            return null;
        }
    }

    internal static ReservationInterval? EffectiveStay(ReservationInterval stay, DateTimeOffset at,
        OperationalPolicyRow? platform, OperationalPolicyRow? site, out bool? allowed)
    {
        var durations = WindowKeys.ToDictionary(k => k, k => Duration(platform, site, k));
        allowed = null;
        if (durations.Values.Any(v => v is null)) return null;
        var min = durations["RESERVATION_MIN_DURATION"]!.Value;
        var max = durations["RESERVATION_MAX_DURATION"]!.Value;
        var buffer = durations["INTER_BOOKING_BUFFER"]!.Value;
        if (min <= TimeSpan.Zero || max < min || buffer > DateTimeOffset.MaxValue - stay.End) return null;
        allowed = stay.MeetsBookingWindow(at, min, max, durations["MAX_ADVANCE_BOOKING"]!.Value);
        return new(stay.Start, stay.End.Add(buffer));
    }

    internal static TimeSpan? Accepted(ReservationRow booking, AcceptedProtectionEvidence evidence,
        IReadOnlyDictionary<Guid, OperationalPolicyRow> history, Dictionary<(Guid Platform, Guid Site), TimeSpan?> windows)
    {
        if (evidence.Window.HasValue) return evidence.Window;
        OperationalPolicyRow? Find(PolicyRevisionReference? reference, Guid? tenant, Guid? site) =>
            reference is not null && history.TryGetValue(reference.Id, out var row) &&
            row.Version == reference.Version && row.TenantId == tenant && row.SiteId == site &&
            row.CreatedAt <= booking.CreatedAt && row.EffectiveFrom <= booking.CreatedAt &&
            (row.IsActive || row.EffectiveUntil.HasValue && row.UpdatedAt >= booking.CreatedAt) &&
            (row.EffectiveUntil is null || booking.CreatedAt < row.EffectiveUntil) ? row : null;
        var platform = Find(evidence.Platform, null, null);
        var site = Find(evidence.Site, booking.TenantId, booking.SiteId);
        if (platform is null || site is null) return null;
        var key = (platform.Id, site.Id);
        if (!windows.TryGetValue(key, out var window))
            windows[key] = window = Duration(platform, site, Protection);
        return window;
    }
}
