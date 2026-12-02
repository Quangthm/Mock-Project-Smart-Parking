using System.Buffers;
using System.Text.Json;
using Microsoft.Net.Http.Headers;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.API.ResourceAvailability;

internal static class ResourceAvailabilityRequestReader
{
    private static readonly JsonDocumentOptions JsonOptions = new() { MaxDepth = 8, AllowDuplicateProperties = false };

    internal static async Task<ReadResourceAvailability> ReadAsync(HttpRequest request, ResourceAvailabilityOptions options, CancellationToken ct)
    {
        if (request.ContentLength > ResourceAvailabilityOptions.RequestBytes) throw TooLarge();
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var type) ||
            !type.MediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase) ||
            type.Charset.HasValue && !HeaderUtilities.RemoveQuotes(type.Charset).Equals("utf-8", StringComparison.OrdinalIgnoreCase) ||
            request.Headers.ContainsKey("Content-Encoding")) throw DiscoveryFailure.Invalid();

        using var body = new MemoryStream();
        var buffer = ArrayPool<byte>.Shared.Rent(16 * 1024);
        try
        {
            int length;
            while ((length = await request.Body.ReadAsync(buffer.AsMemory(), ct)) != 0)
            {
                if (body.Length + length > ResourceAvailabilityOptions.RequestBytes) throw TooLarge();
                body.Write(buffer, 0, length);
            }
        }
        finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
        ct.ThrowIfCancellationRequested();
        using var document = JsonDocument.Parse(body.GetBuffer().AsMemory(0, (int)body.Length), JsonOptions);
        var root = document.RootElement;
        Fields(root, "binding", "structuralObservedAt", "registered", "visible");
        var binding = root.GetProperty("binding");
        Fields(binding, "tenantId", "siteId", "configurationVersion", "modelAssetRevision", "registeredMappingRevision", "category", "evaluation");
        if (String(binding, "category") != ReadResourceAvailability.Category) throw DiscoveryFailure.Invalid();
        var tenant = Id(binding, "tenantId");
        var site = Id(binding, "siteId");
        var version = Id(binding, "configurationVersion");
        var (point, stay) = Selection(binding.GetProperty("evaluation"));
        var observed = Instant(root, "structuralObservedAt");
        var registered = root.GetProperty("registered");
        Fields(registered, "pointComplete", "stayComplete", "resources");
        var members = Rows(registered, row =>
        {
            Fields(row, "slotId", "eligibleAtPoint", "eligibleThroughoutStay", "fixedBackup");
            return new NamedCapacityResource(Id(row, "slotId"), ["CAR"], NullableBool(row, "eligibleAtPoint"),
                NullableBool(row, "eligibleThroughoutStay"), NullableBool(row, "fixedBackup"));
        }, ct);
        var visible = root.GetProperty("visible");
        Fields(visible, "complete", "resources");
        var viewRows = Rows(visible, row =>
        {
            Fields(row, "slotId", "vehicleType", "eligible", "fixedBackup");
            var category = row.GetProperty("vehicleType").GetString();
            if (category is not (null or "CAR" or "MOTORCYCLE")) throw DiscoveryFailure.Invalid();
            return new DiscoveryVisibleResource(Id(row, "slotId"), category, NullableBool(row, "eligible"), NullableBool(row, "fixedBackup"));
        }, ct);
        var view = new DiscoveryVisibleInventory(tenant, site, version, observed, "CAR", stay?.Start ?? point, stay,
            visible.GetProperty("complete").GetBoolean(), viewRows);
        var scope = new DiscoveryCapacityScope(tenant, site, version, observed, members, registered.GetProperty("pointComplete").GetBoolean(),
            registered.GetProperty("stayComplete").GetBoolean(), view);
        return new(scope, Revision(binding, "modelAssetRevision"), Revision(binding, "registeredMappingRevision"),
            point, stay, options.InputMaxAge, ResourceAvailabilityOptions.PositiveSkew);
    }

    private static (DateTimeOffset?, ReservationInterval?) Selection(JsonElement evaluation)
    {
        switch (String(evaluation, "mode"))
        {
            case "current":
                Fields(evaluation, "mode");
                return (null, null);
            case "futurePoint":
                Fields(evaluation, "mode", "targetAt");
                return (Instant(evaluation, "targetAt"), null);
            case "interval":
                Fields(evaluation, "mode", "startAt", "endAt");
                var start = Instant(evaluation, "startAt");
                var end = Instant(evaluation, "endAt");
                if (end <= start) throw DiscoveryFailure.Invalid();
                return (null, new(start, end));
            default: throw DiscoveryFailure.Invalid();
        }
    }

    private static T[] Rows<T>(JsonElement population, Func<JsonElement, T> parse, CancellationToken ct)
    {
        var array = population.GetProperty("resources");
        var count = array.GetArrayLength();
        if (count > DiscoveryCapacityScope.MaxRegisteredIdsPerBatch) throw TooLarge();
        var rows = new T[count];
        var index = 0;
        foreach (var row in array.EnumerateArray())
        {
            ct.ThrowIfCancellationRequested();
            rows[index++] = parse(row);
        }
        return rows;
    }

    private static void Fields(JsonElement element, params ReadOnlySpan<string> names)
    {
        if (element.ValueKind != JsonValueKind.Object || element.GetPropertyCount() != names.Length) throw DiscoveryFailure.Invalid();
        foreach (var name in names)
            if (!element.TryGetProperty(name, out _)) throw DiscoveryFailure.Invalid();
    }

    private static string String(JsonElement obj, string name) => obj.GetProperty(name).GetString() ?? throw DiscoveryFailure.Invalid();

    private static bool? NullableBool(JsonElement obj, string name) =>
        obj.GetProperty(name).ValueKind == JsonValueKind.Null ? null : obj.GetProperty(name).GetBoolean();

    private static Guid Id(JsonElement obj, string name) =>
        obj.GetProperty(name).TryGetGuid(out var value) && value != Guid.Empty ? value : throw DiscoveryFailure.Invalid();

    private static DateTimeOffset Instant(JsonElement obj, string name)
    {
        var field = obj.GetProperty(name);
        return field.GetString() is { Length: >= 20 } s && s.EndsWith('Z') && field.TryGetDateTimeOffset(out var time) && time != default
            ? time : throw DiscoveryFailure.Invalid();
    }

    private static string Revision(JsonElement obj, string name)
    {
        var value = String(obj, name);
        return value.Length <= 128 && !string.IsNullOrWhiteSpace(value) ? value : throw DiscoveryFailure.Invalid();
    }

    private static DiscoveryFailure TooLarge() => new(413, "REQUEST_TOO_LARGE");
}
