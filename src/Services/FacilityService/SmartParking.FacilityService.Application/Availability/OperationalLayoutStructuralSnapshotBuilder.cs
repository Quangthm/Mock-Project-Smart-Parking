using System.Text.Json;
using SmartParking.FacilityService.Application.DTOs;

namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Pure builder computing exclusive CAR registered membership, independent backup/eligibility flags,
/// unknown-safe nullability, and real completeness flags for the .3b structural snapshot.
/// </summary>
public static class OperationalLayoutStructuralSnapshotBuilder
{
    private const int MaxUnionIds = 2048;

    private readonly record struct VehicleClassification(
        bool IsExclusiveCar,
        string? VisibleVehicleType,
        bool CompromisesRegisteredCompleteness,
        bool CompromisesVisibleCompleteness);

    public static OperationalLayoutStructuralSnapshot Build(
        Guid tenantId,
        Guid siteId,
        Guid? configurationVersion,
        string? modelFileName,
        string? lotType,
        DateTimeOffset structuralObservedAt,
        string siteStatus,
        IReadOnlyList<OperationalLayoutStructuralSlotFact> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);

        var siteIsActive = string.Equals(siteStatus, "ACTIVE", StringComparison.OrdinalIgnoreCase);
        var registeredResources = new List<RegisteredAvailabilityResource>();
        var registeredMappings = new List<RegisteredSlotMappingEntry>();
        var visibleResources = new List<VisibleAvailabilityResource>();
        var unionSlotIds = new HashSet<Guid>();

        var registeredPointComplete = tenantId != Guid.Empty && siteId != Guid.Empty;
        var visibleComplete = tenantId != Guid.Empty && siteId != Guid.Empty;

        foreach (var slot in slots)
        {
            if (slot.SlotId == Guid.Empty || string.IsNullOrWhiteSpace(slot.SlotCode))
            {
                registeredPointComplete = false;
                if (slot.IsVisible)
                    visibleComplete = false;
                continue;
            }

            var classification = ClassifyVehicleMembership(
                slot.RawSupportedVehicleType,
                slot.CompatibleVehicleTypes);

            if (classification.CompromisesRegisteredCompleteness)
                registeredPointComplete = false;
            if (slot.IsVisible && classification.CompromisesVisibleCompleteness)
                visibleComplete = false;

            var eligible = ResolveEligibility(siteIsActive, slot);
            var fixedBackup = ResolveFixedBackup(slot.ReservationState);

            if (classification.IsExclusiveCar)
            {
                unionSlotIds.Add(slot.SlotId);
                registeredResources.Add(new RegisteredAvailabilityResource(
                    slot.SlotId,
                    eligible,
                    EligibleThroughoutStay: null,
                    fixedBackup));

                registeredMappings.Add(new RegisteredSlotMappingEntry(
                    slot.SlotId,
                    slot.SlotCode,
                    ExtractMeshBinding(slot.Coordinates3D, slot.SlotCode)));
            }

            if (slot.IsVisible)
            {
                unionSlotIds.Add(slot.SlotId);
                visibleResources.Add(new VisibleAvailabilityResource(
                    slot.SlotId,
                    classification.VisibleVehicleType,
                    eligible,
                    fixedBackup));
            }
        }

        if (unionSlotIds.Count > MaxUnionIds)
        {
            registeredPointComplete = false;
            visibleComplete = false;
        }

        return new OperationalLayoutStructuralSnapshot(
            tenantId,
            siteId,
            configurationVersion,
            modelFileName,
            lotType,
            structuralObservedAt,
            registeredPointComplete,
            registeredResources,
            visibleComplete,
            visibleResources,
            registeredMappings);
    }

    public static string ExtractMeshBinding(string? coordinates3dJson, string fallbackSlotCode)
    {
        if (!string.IsNullOrWhiteSpace(coordinates3dJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(coordinates3dJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    if (doc.RootElement.TryGetProperty("meshBinding", out var meshBindingEl) &&
                        meshBindingEl.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(meshBindingEl.GetString()))
                    {
                        return meshBindingEl.GetString()!;
                    }

                    if (doc.RootElement.TryGetProperty("meshName", out var meshNameEl) &&
                        meshNameEl.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(meshNameEl.GetString()))
                    {
                        return meshNameEl.GetString()!;
                    }
                }
            }
            catch (JsonException)
            {
            }
        }

        return fallbackSlotCode;
    }

    private static VehicleClassification ClassifyVehicleMembership(
        string? rawSupportedVehicleType,
        IReadOnlySet<string>? compatibleVehicleTypes)
    {
        var rawNormalized = NormalizeCategory(rawSupportedVehicleType);
        var rawWasInvalid = !string.IsNullOrWhiteSpace(rawSupportedVehicleType) && rawNormalized is null;

        if (compatibleVehicleTypes is { Count: > 0 })
        {
            var normalized = new HashSet<string>(StringComparer.Ordinal);
            var hasInvalidToken = false;

            foreach (var raw in compatibleVehicleTypes)
            {
                var token = NormalizeCategory(raw);
                if (token is null)
                {
                    hasInvalidToken = true;
                    continue;
                }

                normalized.Add(token);
            }

            if (hasInvalidToken || normalized.Count == 0 || rawWasInvalid)
                return new(false, null, true, true);

            if (normalized.Count == 1 && normalized.Contains("CAR"))
            {
                if (rawNormalized is not null && rawNormalized != "CAR")
                    return new(false, null, true, true);

                return new(true, "CAR", false, false);
            }

            if (normalized.Contains("CAR"))
                return new(false, null, true, true);

            if (normalized.Count == 1 && normalized.Contains("MOTORCYCLE"))
            {
                if (rawNormalized is not null && rawNormalized != "MOTORCYCLE")
                    return new(false, null, false, true);

                return new(false, "MOTORCYCLE", false, false);
            }

            return new(false, null, false, normalized.Count > 1);
        }

        if (rawWasInvalid || rawNormalized is null)
            return new(false, null, true, true);

        return rawNormalized switch
        {
            "CAR" => new(true, "CAR", false, false),
            "MOTORCYCLE" => new(false, "MOTORCYCLE", false, false),
            "OVERSIZED" => new(false, null, false, false),
            _ => new(false, null, true, true)
        };
    }

    private static string? NormalizeCategory(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim().ToUpperInvariant();
        return trimmed is "CAR" or "MOTORCYCLE" or "OVERSIZED" ? trimmed : null;
    }

    private static bool? ResolveEligibility(bool siteIsActive, OperationalLayoutStructuralSlotFact slot)
    {
        if (!siteIsActive ||
            slot.IsBlockedByOverlay ||
            slot.PhysicalState is PhysicalState.MAINTENANCE or PhysicalState.UNAVAILABLE)
        {
            return false;
        }

        if (slot.PhysicalState == PhysicalState.UNKNOWN || !Enum.IsDefined(slot.PhysicalState))
            return null;

        return true;
    }

    private static bool? ResolveFixedBackup(ReservationState reservationState) =>
        Enum.IsDefined(reservationState) ? reservationState == ReservationState.BACKUP : null;
}
