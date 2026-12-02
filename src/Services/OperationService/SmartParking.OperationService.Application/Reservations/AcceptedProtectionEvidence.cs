using System.Text.Json;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Reservations;

public sealed record AcceptedProtectionEvidence(TimeSpan? Window, PolicyRevisionReference? Platform, PolicyRevisionReference? Site)
{
    public static AcceptedProtectionEvidence Read(string? snapshot)
    {
        if (!string.IsNullOrWhiteSpace(snapshot))
        {
            try
            {
                using var document = JsonDocument.Parse(snapshot);
                var root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (root.TryGetProperty("Values", out var values) && values.ValueKind == JsonValueKind.Object &&
                        values.TryGetProperty("RESERVATION_PROTECTION_WINDOW", out var value) &&
                        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var minutes) && minutes >= 0)
                        return new(TimeSpan.FromMinutes(minutes), null, null);
                    return new(null, Reference(root, "Platform"), Reference(root, "Site"));
                }
            }
            catch (JsonException) { /* Unreadable historical evidence. */ }
        }
        return new(null, null, null);
    }

    private static PolicyRevisionReference? Reference(JsonElement root, string key) =>
        root.TryGetProperty(key, out var node) && node.ValueKind == JsonValueKind.Object &&
        node.TryGetProperty("Id", out var id) && id.ValueKind == JsonValueKind.String &&
        id.TryGetGuid(out var guid) && guid != Guid.Empty &&
        node.TryGetProperty("Version", out var version) && version.ValueKind == JsonValueKind.Number &&
        version.TryGetInt32(out var number) && number > 0 ? new(guid, number) : null;
}
