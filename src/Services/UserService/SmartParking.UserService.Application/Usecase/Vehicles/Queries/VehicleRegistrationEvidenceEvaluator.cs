using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.ValueObjects;
using UserService.Application.Common.Interfaces.Persistence;

namespace UserService.Application.Usecase.Vehicles;

public static class VehicleRegistrationEvidenceEvaluator
{
    public static VehicleRegistrationEvidenceResult Evaluate(
        Guid accountId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        int limit,
        DateTimeOffset asOfUtc,
        IReadOnlyList<RegisteredVehicle> ownedRelevant,
        IReadOnlyList<RegisteredVehicle> integrityRelevant,
        bool integrityBoundExceeded,
        bool provenanceEstablished = true)
    {
        var context = new VehicleRegistrationEvidenceEvaluationContext(
            asOfUtc,
            "CONTROLLED_USER_DB_READS",
            "NOT_SINGLE_SNAPSHOT_OR_COMMIT_WATERMARKED");

        if (!provenanceEstablished)
            return Invalid(accountId, context, "PROVENANCE_UNESTABLISHED");

        if (integrityBoundExceeded)
            return Invalid(accountId, context, "CROSS_ACCOUNT_INTEGRITY_NOT_BOUNDED");

        if (integrityRelevant.Any(vehicle => vehicle.AccountId is null))
            return Invalid(accountId, context, "NULL_ATTRIBUTION_CONFLICT");

        if (ownedRelevant.Any(vehicle => !IsValidPeriod(vehicle, accountId, fromUtc, toUtc)))
            return Invalid(accountId, context, "RELEVANT_INVALID_PERIOD");

        if (HasDuplicatePeriodIdentity(ownedRelevant) || HasDuplicatePeriodIdentity(integrityRelevant))
            return Invalid(accountId, context, "DUPLICATE_PERIOD_IDENTITY");

        if (HasOverlappingPeriods(ownedRelevant, accountId))
            return Invalid(accountId, context, "OVERLAPPING_SAME_ACCOUNT_PERIODS");

        if (HasCrossAccountConflict(ownedRelevant, integrityRelevant))
            return Invalid(accountId, context, "CROSS_ACCOUNT_CONTRADICTORY_PERIODS");

        var visible = ownedRelevant
            .Where(vehicle => IsRelevant(vehicle, fromUtc, toUtc))
            .OrderBy(vehicle => vehicle.CreatedAt)
            .ThenBy(vehicle => vehicle.Id)
            .Take(limit)
            .Select(vehicle => new VehicleRegistrationPeriodEvidence(
                vehicle.Id,
                vehicle.CanonicalPlate,
                vehicle.VehicleType,
                vehicle.CreatedAt,
                vehicle.DeletedAt))
            .ToArray();

        if (ownedRelevant.Count > limit)
            return new VehicleRegistrationEvidenceResult(
                accountId,
                "TRUNCATED",
                false,
                "EVIDENCE_BOUND_REACHED",
                context,
                []);

        if (visible.Length == 0)
            return new VehicleRegistrationEvidenceResult(
                accountId,
                "COMPLETE",
                true,
                null,
                context,
                visible);

        return new VehicleRegistrationEvidenceResult(
            accountId,
            "COMPLETE",
            true,
            null,
            context,
            visible);
    }

    private static VehicleRegistrationEvidenceResult Invalid(
        Guid accountId,
        VehicleRegistrationEvidenceEvaluationContext context,
        string reason) =>
        new(accountId, "INVALID", false, reason, context, []);

    private static bool IsValidPeriod(
        RegisteredVehicle vehicle,
        Guid accountId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc)
    {
        if (vehicle.Id == Guid.Empty || vehicle.AccountId != accountId)
            return false;
        if (vehicle.DeletedAt is { } removed && removed <= vehicle.CreatedAt)
            return false;
        if (vehicle.CreatedAt == default || vehicle.CanonicalPlate.Length == 0)
            return false;
        if (!LicensePlateNormalizer.TryNormalize(vehicle.CanonicalPlate, vehicle.VehicleType, out var canonical)
            || canonical != vehicle.CanonicalPlate)
            return false;
        if (!IsRelevant(vehicle, fromUtc, toUtc))
            return false;
        return true;
    }

    private static bool IsRelevant(RegisteredVehicle vehicle, DateTimeOffset fromUtc, DateTimeOffset toUtc) =>
        vehicle.CreatedAt < toUtc
        && (vehicle.DeletedAt is null || vehicle.DeletedAt.Value > fromUtc);

    private static bool HasDuplicatePeriodIdentity(IReadOnlyList<RegisteredVehicle> vehicles) =>
        vehicles.GroupBy(vehicle => vehicle.Id).Any(group => group.Count() > 1);

    private static bool HasOverlappingPeriods(IReadOnlyList<RegisteredVehicle> vehicles, Guid accountId)
    {
        var periods = vehicles
            .Where(vehicle => vehicle.AccountId == accountId)
            .GroupBy(vehicle => new { vehicle.CanonicalPlate, vehicle.VehicleType })
            .Select(group => group.OrderBy(vehicle => vehicle.CreatedAt).ThenBy(vehicle => vehicle.Id).ToArray());

        foreach (var periodGroup in periods)
        {
            for (var i = 0; i < periodGroup.Length; i++)
            for (var j = i + 1; j < periodGroup.Length; j++)
                if (IntervalsOverlap(periodGroup[i], periodGroup[j]))
                    return true;
        }
        return false;
    }

    private static bool HasCrossAccountConflict(
        IReadOnlyList<RegisteredVehicle> owned,
        IReadOnlyList<RegisteredVehicle> integrity)
    {
        foreach (var ownedPeriod in owned)
        foreach (var otherPeriod in integrity)
        {
            if (otherPeriod.AccountId == ownedPeriod.AccountId)
                continue;
            if (otherPeriod.AccountId is null)
                return true;
            if (!string.Equals(otherPeriod.CanonicalPlate, ownedPeriod.CanonicalPlate, StringComparison.Ordinal))
                continue;
            if (IntervalsOverlap(ownedPeriod, otherPeriod))
                return true;
        }
        return false;
    }

    private static bool IntervalsOverlap(RegisteredVehicle left, RegisteredVehicle right)
    {
        var leftEnd = left.DeletedAt ?? DateTimeOffset.MaxValue;
        var rightEnd = right.DeletedAt ?? DateTimeOffset.MaxValue;
        return left.CreatedAt < rightEnd && right.CreatedAt < leftEnd;
    }
}
