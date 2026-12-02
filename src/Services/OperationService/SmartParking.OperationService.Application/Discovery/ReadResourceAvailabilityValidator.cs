using FluentValidation;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Discovery;

public sealed class ReadResourceAvailabilityValidator : AbstractValidator<ReadResourceAvailability>
{
    public ReadResourceAvailabilityValidator()
    {
        RuleFor(q => q).CustomAsync((q, _, ct) =>
        {
            ValidatePopulation(q, ct);
            return Task.CompletedTask;
        });
    }

    private static void ValidatePopulation(ReadResourceAvailability q, CancellationToken ct)
    {
        var scope = q.Scope;
        var view = scope.VisibleInventory;
        if (view is null || scope.TenantId == Guid.Empty || scope.SiteId == Guid.Empty || scope.ConfigurationVersion == Guid.Empty ||
            scope.FacilityObservedAt == default || view.TenantId != scope.TenantId || view.SiteId != scope.SiteId ||
            view.ConfigurationVersion != scope.ConfigurationVersion || view.FacilityObservedAt != scope.FacilityObservedAt ||
            view.RequestedCategory != ReadResourceAvailability.Category || view.TargetAt != q.SelectedPoint || view.RequestedStay != q.Stay ||
            q.Stay is not null && (q.TargetAt.HasValue || q.Stay.End - q.Stay.Start > TimeSpan.FromHours(24)) ||
            q.Stay is null && scope.StayStockComplete)
            throw DiscoveryFailure.Invalid();

        var registered = new Dictionary<Guid, NamedCapacityResource>();
        foreach (var member in scope.Resources)
        {
            ct.ThrowIfCancellationRequested();
            if (member.SlotId == Guid.Empty || !registered.TryAdd(member.SlotId, member) ||
                q.Stay is null && member.EligibleThroughoutRequestedStay.HasValue ||
                member.EligibleThroughoutRequestedStay == true && member.EligibleAtPoint == false)
                throw DiscoveryFailure.Invalid();
        }
        var visible = new HashSet<Guid>();
        var count = registered.Count;
        foreach (var row in view.Resources)
        {
            ct.ThrowIfCancellationRequested();
            if (row.SlotId == Guid.Empty || !visible.Add(row.SlotId)) throw DiscoveryFailure.Invalid();
            if (registered.TryGetValue(row.SlotId, out var member))
            {
                var eligibility = q.Stay is null ? member.EligibleAtPoint : member.EligibleThroughoutRequestedStay;
                if (row.VehicleType is not (null or ReadResourceAvailability.Category) ||
                    Conflicts(row.Eligible, eligibility) || Conflicts(row.FixedBackup, member.FixedBackup))
                    throw DiscoveryFailure.Invalid();
            }
            else
            {
                count++;
                if (row.VehicleType == ReadResourceAvailability.Category &&
                    (scope.PointStockComplete || q.Stay is not null && scope.StayStockComplete))
                    throw DiscoveryFailure.Invalid();
            }
        }
        if (count > DiscoveryCapacityScope.MaxRegisteredIdsPerBatch) throw new DiscoveryFailure(413, "REQUEST_TOO_LARGE");
    }

    private static bool Conflicts(bool? left, bool? right) => left.HasValue && right.HasValue && left != right;
}
