using SmartParking.FacilityService.Application.DTOs;

namespace SmartParking.FacilityService.Application.Availability;

/// <summary>
/// Pure composer joining verified .3b availability by <c>SlotId</c> and retiring local <c>AvailableCarSlots</c>/<c>IsBookable</c> on Operator layouts.
/// </summary>
public static class OperationalLayoutPrivateAvailabilityComposer
{
    public static OperationalLayoutProjectionDto Compose(
        OperationalLayoutProjectionDto layout,
        ResourceAvailabilityBinding expectedBinding,
        string expectedViewGeneration,
        string actualViewGeneration,
        ResourceAvailabilityReadResult result)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(expectedBinding);
        ArgumentNullException.ThrowIfNull(result);

        if (string.IsNullOrWhiteSpace(expectedViewGeneration) ||
            !string.Equals(expectedViewGeneration, actualViewGeneration, StringComparison.Ordinal))
        {
            return ComposeUnknown(layout, expectedBinding, expectedViewGeneration, "VIEW_GENERATION_DRIFT");
        }

        if (!result.IsSuccess || result.Data is null)
        {
            var reason = string.IsNullOrWhiteSpace(result.ErrorCode)
                ? ResourceAvailabilityErrorCode.DependencyUnavailable
                : result.ErrorCode;
            return ComposeUnknown(layout, expectedBinding, expectedViewGeneration, reason);
        }

        var data = result.Data;
        if (!BindingsMatch(expectedBinding, data.Binding))
            return ComposeUnknown(layout, expectedBinding, expectedViewGeneration, "BINDING_DRIFT");

        var bySlotId = new Dictionary<Guid, ResourceAvailabilitySlotResult>(data.Resources.Count);
        foreach (var resource in data.Resources)
        {
            if (!bySlotId.TryAdd(resource.SlotId, resource))
                return ComposeUnknown(layout, expectedBinding, expectedViewGeneration, "DUPLICATE_SLOT_RESULT");
        }

        var slots = new SlotVisualStateDto[layout.Slots.Count];
        for (var i = 0; i < layout.Slots.Count; i++)
        {
            var slot = layout.Slots[i];
            if (!bySlotId.TryGetValue(slot.SlotId, out var matched))
            {
                slots[i] = NeutralizeSlot(slot);
                continue;
            }

            slots[i] = slot with
            {
                PhysicalState = ResolvePhysicalState(slot.PhysicalState, matched.ActuallyOccupied, matched.Calculation),
                ReservationState = ResolveReservationState(slot.ReservationState, matched.Calculation),
                IsBookable = null,
                Availability = new SlotPrivateAvailabilityDto(
                    matched.ActuallyOccupied,
                    matched.OccupiedAtTarget,
                    matched.Calculation)
            };
        }

        return layout with
        {
            Metrics = layout.Metrics with { AvailableCarSlots = null },
            Slots = slots,
            PrivateAvailability = new OperationalLayoutPrivateAvailabilityDto(
                data.Binding,
                data.PointComplete,
                data.StayComplete,
                data.VisibleComplete,
                data.G,
                data.W,
                data.B,
                data.Outcome,
                data.Reason,
                expectedViewGeneration),
            StructuralSnapshot = null
        };
    }

    public static OperationalLayoutProjectionDto ComposeUnknown(
        OperationalLayoutProjectionDto layout,
        ResourceAvailabilityBinding? binding,
        string viewGeneration,
        string reason)
    {
        ArgumentNullException.ThrowIfNull(layout);

        var slots = new SlotVisualStateDto[layout.Slots.Count];
        for (var i = 0; i < layout.Slots.Count; i++)
            slots[i] = NeutralizeSlot(layout.Slots[i]);

        var mode = binding?.Evaluation.Mode ?? ResourceAvailabilityEvaluationMode.Current;
        var wMeasure = mode == ResourceAvailabilityEvaluationMode.Interval
            ? ResourceAvailabilityMeasure.Inapplicable
            : ResourceAvailabilityMeasure.Unknown;
        var bMeasure = mode == ResourceAvailabilityEvaluationMode.Interval
            ? ResourceAvailabilityMeasure.Unknown
            : ResourceAvailabilityMeasure.Inapplicable;

        var fallbackBinding = binding ?? new ResourceAvailabilityBinding(
            Guid.Empty,
            layout.SiteId,
            Guid.Empty,
            "unknown",
            "unknown",
            "CAR",
            ResourceAvailabilityEvaluation.Current());

        return layout with
        {
            Metrics = layout.Metrics with { AvailableCarSlots = null },
            Slots = slots,
            PrivateAvailability = new OperationalLayoutPrivateAvailabilityDto(
                fallbackBinding,
                PointComplete: false,
                StayComplete: false,
                VisibleComplete: false,
                G: ResourceAvailabilityMeasure.Unknown,
                W: wMeasure,
                B: bMeasure,
                Outcome: "degraded",
                Reason: reason,
                ViewGeneration: viewGeneration),
            StructuralSnapshot = null
        };
    }

    private static SlotVisualStateDto NeutralizeSlot(SlotVisualStateDto slot) => slot with
    {
        PhysicalState = slot.PhysicalState is PhysicalState.MAINTENANCE or PhysicalState.UNAVAILABLE ? slot.PhysicalState : PhysicalState.UNKNOWN,
        ReservationState = ReservationState.UNRESERVED,
        SessionType = null,
        IsEvCharging = false,
        IsBookable = null,
        OperatorContext = null,
        Availability = null
    };

    private static PhysicalState ResolvePhysicalState(
        PhysicalState current,
        bool? actuallyOccupied,
        ResourceAvailabilityCalculation? calculation)
    {
        if (actuallyOccupied == true)
            return PhysicalState.OCCUPIED;

        if (current is PhysicalState.MAINTENANCE or PhysicalState.UNAVAILABLE)
            return current;

        if (calculation is { Overlay: null })
            return PhysicalState.UNKNOWN;

        return actuallyOccupied == false ? PhysicalState.AVAILABLE : PhysicalState.UNKNOWN;
    }

    private static ReservationState ResolveReservationState(
        ReservationState current,
        ResourceAvailabilityCalculation? calculation)
    {
        if (calculation?.Overlay is null)
            return current;

        return calculation.Overlay switch
        {
            "BACKUP" => ReservationState.BACKUP,
            "RESERVED" => ReservationState.RESERVED,
            "PROTECTED" => ReservationState.PROTECTED,
            "UNRESERVED" => ReservationState.UNRESERVED,
            _ => current
        };
    }

    private static bool BindingsMatch(ResourceAvailabilityBinding expected, ResourceAvailabilityBinding actual)
    {
        if (expected.TenantId != actual.TenantId ||
            expected.SiteId != actual.SiteId ||
            expected.ConfigurationVersion != actual.ConfigurationVersion ||
            !string.Equals(expected.ModelAssetRevision, actual.ModelAssetRevision, StringComparison.Ordinal) ||
            !string.Equals(expected.RegisteredMappingRevision, actual.RegisteredMappingRevision, StringComparison.Ordinal) ||
            !string.Equals(expected.Category, actual.Category, StringComparison.Ordinal) ||
            expected.Evaluation.Mode != actual.Evaluation.Mode)
        {
            return false;
        }

        return expected.Evaluation.Mode switch
        {
            ResourceAvailabilityEvaluationMode.Current =>
                actual.Evaluation.TargetAt is null &&
                actual.Evaluation.StartAt is null &&
                actual.Evaluation.EndAt is null,
            ResourceAvailabilityEvaluationMode.FuturePoint =>
                expected.Evaluation.TargetAt?.ToUniversalTime() == actual.Evaluation.TargetAt?.ToUniversalTime() &&
                actual.Evaluation.StartAt is null &&
                actual.Evaluation.EndAt is null,
            ResourceAvailabilityEvaluationMode.Interval =>
                actual.Evaluation.TargetAt is null &&
                expected.Evaluation.StartAt?.ToUniversalTime() == actual.Evaluation.StartAt?.ToUniversalTime() &&
                expected.Evaluation.EndAt?.ToUniversalTime() == actual.Evaluation.EndAt?.ToUniversalTime(),
            _ => false
        };
    }
}
