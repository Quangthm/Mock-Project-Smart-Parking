using SmartParking.FacilityService.Domain;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.FacilityService.Tests.Discovery;

/// <summary>
/// Pure structural evidence evaluator for SPARK-408 (M01-M03) and .2b contract verification,
/// plus bridge helpers to <see cref="ReservationAvailability"/>.
/// </summary>
internal static class NamedMotorcycleEvidenceEvaluator
{
    public static MotorcycleCandidateSiteEvidence Evaluate(MotorcycleSiteFixture fixture, string vehicleType)
    {
        if (vehicleType is not ("CAR" or "MOTORCYCLE"))
            throw new ArgumentException($"Unsupported discovery vehicle category '{vehicleType}'.", nameof(vehicleType));

        var complete = true;
        var slots = new List<MotorcycleCandidateSlotEvidence>();

        foreach (var slot in fixture.Slots)
        {
            if (slot.Deleted) continue;

            if (slot.SiteId != fixture.SiteId || slot.TenantId != fixture.TenantId ||
                slot.SlotId == Guid.Empty || slot.HasForeignCompatibilityScope)
            {
                throw new StructureException("CATALOGUE_UNAVAILABLE", "Candidate scope could not be established.");
            }

            var categories = ResolveCategories(slot);
            if (categories.Length == 0 || slot.HasBrokenAncestry)
            {
                complete = false;
                slots.Add(new(slot.SlotId, null, ResolveFixedBackup(slot)));
                continue;
            }

            if (categories.Length > 1 || categories.Any(c => c is not ("CAR" or "MOTORCYCLE")))
            {
                if (categories.Contains(vehicleType, StringComparer.Ordinal))
                {
                    complete = false;
                    slots.Add(new(slot.SlotId, null, ResolveFixedBackup(slot)));
                }
                continue;
            }

            if (!string.Equals(categories[0], vehicleType, StringComparison.Ordinal))
                continue;

            bool? eligible;
            if (slot.PhysicalState is "MAINTENANCE" or "UNAVAILABLE" || slot.HasActiveRestriction)
                eligible = false;
            else if (slot.PhysicalState == "UNKNOWN" || slot.HasUnknownRestriction)
                eligible = null;
            else
                eligible = true;

            slots.Add(new(slot.SlotId, eligible, ResolveFixedBackup(slot)));
        }

        // Unrepresented pooled capacity (e.g. DEMO-HQ MOTORCYCLE = 2 with 0 named bays) cannot be certified complete.
        if (fixture.PooledCapacities.TryGetValue(vehicleType, out var pooled) && pooled > slots.Count)
            complete = false;

        // Absence of named rows is only complete-empty with positive owner proof (no pool).
        if (vehicleType == "MOTORCYCLE" && slots.Count == 0 && !fixture.OwnerCertifiedNoMotorcyclePool)
            complete = false;

        return new MotorcycleCandidateSiteEvidence(
            fixture.SiteId,
            fixture.TenantId,
            fixture.ConfigurationVersion,
            complete,
            slots);
    }

    public static NamedCapacityResource[] ToNamedCapacityResources(
        MotorcycleCandidateSiteEvidence evidence,
        string vehicleType) =>
        evidence.Slots
            .Select(slot => new NamedCapacityResource(
                slot.SlotId,
                [vehicleType],
                slot.Eligible,
                slot.Eligible,
                slot.FixedBackup))
            .ToArray();

    public static AvailabilityCoverage ToCoverage(MotorcycleCandidateSiteEvidence evidence) =>
        evidence.RegisteredMembershipComplete
            ? AvailabilityCoverage.Complete
            : AvailabilityCoverage.Operational | AvailabilityCoverage.Admissions | AvailabilityCoverage.Quota;

    private static string[] ResolveCategories(MotorcycleSlotFixtureRecord slot)
    {
        if (slot.CompatibleCategories.Count > 0)
            return slot.CompatibleCategories.Distinct(StringComparer.Ordinal).ToArray();
        return string.IsNullOrWhiteSpace(slot.PrimaryVehicleType) ? [] : [slot.PrimaryVehicleType];
    }

    private static bool? ResolveFixedBackup(MotorcycleSlotFixtureRecord slot) =>
        slot.FixedBackupUnknown ? null : slot.ReservationState == "BACKUP";
}
