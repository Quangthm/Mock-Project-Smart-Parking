using System.Text.Json;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.API.ResourceAvailability;

internal static class ResourceAvailabilityResponseWriter
{
    internal static ReadOnlyMemory<byte> Prepare(ReadResourceAvailability query, DiscoveryCapacityResult result,
        string trace, int limit, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var scope = query.Scope;
        var visible = scope.VisibleInventory!;
        var calc = result.Calculation;
        var interval = query.Stay is not null;
        var current = query.Purpose == AvailabilityEvaluationPurpose.Current;
        var g = calc?.G ?? AvailabilityMeasure.Unknown;
        var w = calc?.W ?? (interval ? AvailabilityMeasure.Inapplicable : AvailabilityMeasure.Unknown);
        var b = calc?.B ?? (interval ? AvailabilityMeasure.Unknown : AvailabilityMeasure.Inapplicable);
        if (g.Quality == AvailabilityQuality.Inapplicable || g.Minimum < 0 || b.Minimum < 0 ||
            (b.Quality == AvailabilityQuality.Inapplicable) == interval ||
            (w.Quality == AvailabilityQuality.Inapplicable) != interval ||
            !current && !interval && w.Quality != AvailabilityQuality.Unknown)
            throw DiscoveryFailure.Unavailable();

        var members = scope.Resources.Select(r => r.SlotId).ToHashSet();
        var allowed = visible.Resources.Select(r => r.SlotId).ToHashSet();
        if (calc?.Resources.Count > members.Count || calc?.OccupationObservations.Count > allowed.Count)
            throw DiscoveryFailure.Unavailable();
        var rows = new Dictionary<Guid, Domain.Reservations.ResourceAvailability>();
        var observations = new Dictionary<Guid, ResourceOccupationObservation>();
        if (calc is not null)
        {
            foreach (var row in calc.Resources)
            {
                ct.ThrowIfCancellationRequested();
                if (!members.Contains(row.SlotId) || !rows.TryAdd(row.SlotId, row) ||
                    row.Overlay is not (null or "BACKUP" or "RESERVED" or "PROTECTED" or "UNRESERVED"))
                    throw DiscoveryFailure.Unavailable();
            }
            foreach (var observation in calc.OccupationObservations)
            {
                ct.ThrowIfCancellationRequested();
                if (!allowed.Contains(observation.SlotId) || !observations.TryAdd(observation.SlotId, observation))
                    throw DiscoveryFailure.Unavailable();
            }
        }

        // A fixed backing array makes the uncompressed byte cap effective before any success headers.
        var buffer = new byte[limit];
        using var stream = new MemoryStream(buffer);
        stream.SetLength(0);
        try
        {
            using var json = new Utf8JsonWriter(stream);
            json.WriteStartObject();
            json.WriteBoolean("success", true);
            json.WriteString("traceId", trace);
            json.WriteStartObject("data");
            json.WritePropertyName("binding");
            JsonSerializer.Serialize(json, new { tenantId = scope.TenantId, siteId = scope.SiteId,
                configurationVersion = scope.ConfigurationVersion, modelAssetRevision = query.ModelAssetRevision,
                registeredMappingRevision = query.RegisteredMappingRevision, category = ReadResourceAvailability.Category,
                evaluation = Selection(query) });
            json.WriteBoolean("pointComplete", scope.PointStockComplete);
            json.WriteBoolean("stayComplete", scope.StayStockComplete);
            json.WriteBoolean("visibleComplete", visible.Complete);
            Measure(json, "g", g);
            Measure(json, "w", w);
            Measure(json, "b", b);
            bool partial = g.Exact is null || current && w.Exact is null || interval && b.Exact is null;
            json.WriteStartArray("resources");
            if (calc is not null)
            {
                foreach (var id in allowed.Order())
                {
                    ct.ThrowIfCancellationRequested();
                    observations.TryGetValue(id, out var occupation);
                    rows.TryGetValue(id, out var row);
                    partial |= !occupation.ActuallyOccupied.HasValue || !occupation.OccupiedAtTarget.HasValue ||
                        members.Contains(id) && (row?.GenerallyAvailable is null || row.Eligible is null || row.FixedBackup is null ||
                        row.CommercialCommitment is null || row.UnpaidCommitment is null || row.AdvanceProtection is null ||
                        row.EffectiveAllocation is null || interval && row.IntervalCompatible is null);
                    JsonSerializer.Serialize(json, new { slotId = id, actuallyOccupied = occupation.ActuallyOccupied,
                        occupiedAtTarget = occupation.OccupiedAtTarget, calculation = row is null ? null : new
                        {
                            commercialCommitment = row.CommercialCommitment, unpaidCommitment = row.UnpaidCommitment,
                            advanceProtection = row.AdvanceProtection, effectiveAllocation = row.EffectiveAllocation,
                            fixedBackup = row.FixedBackup, eligibleAtPoint = row.Eligible, overlay = row.Overlay,
                            generallyAvailable = row.GenerallyAvailable, intervalCompatible = row.IntervalCompatible
                        } });
                    json.Flush();
                }
            }
            json.WriteEndArray();
            var reason = query.SelectedPoint < result.EvaluatedAt ? "TARGET_ELAPSED" :
                calc is null ? "CALCULATION_UNKNOWN" : !scope.PointStockComplete || interval && !scope.StayStockComplete ? "REGISTERED_INCOMPLETE" :
                !visible.Complete ? "VISIBLE_INCOMPLETE" : partial ? "PARTIAL_EVIDENCE" : null;
            json.WriteString("outcome", reason is null ? "evaluated" : "degraded");
            json.WriteString("reason", reason);
            json.WriteEndObject();
            json.WriteEndObject();
            json.Flush();
            ct.ThrowIfCancellationRequested();
            return buffer.AsMemory(0, checked((int)stream.Length));
        }
        catch (NotSupportedException) { throw DiscoveryFailure.Unavailable(); } // Fixed stream would exceed its cap.
    }

    private static object Selection(ReadResourceAvailability query)
    {
        if (query.Stay is { } stay) return new { mode = "interval", startAt = stay.Start.UtcDateTime, endAt = stay.End.UtcDateTime };
        if (query.TargetAt is { } point) return new { mode = "futurePoint", targetAt = point.UtcDateTime };
        return new { mode = "current" };
    }

    private static void Measure(Utf8JsonWriter writer, string name, AvailabilityMeasure value)
    {
        var quality = value.Quality switch
        {
            AvailabilityQuality.Exact => "exact", AvailabilityQuality.LowerBound => "lowerBound",
            AvailabilityQuality.Unknown => "unknown", AvailabilityQuality.Inapplicable => "inapplicable",
            _ => throw DiscoveryFailure.Unavailable()
        };
        writer.WritePropertyName(name);
        JsonSerializer.Serialize(writer, new { quality, exact = value.Exact, minimum = value.Minimum });
    }
}
