namespace SmartParking.OperationService.Domain.Reservations;

public static class ReservationAvailability
{
    public static AvailabilityDecision Evaluate(CapacityDemand proposed, IReadOnlyList<CapacityDemand> claims,
        IReadOnlyList<CapacityVisit> visits, int? maxReservationQuota,
        DateTimeOffset evaluatedAt, TimeSpan occupancyProjection,
        IReadOnlyList<CapacityAllocation>? unresolvedAllocations = null, CancellationToken cancellationToken = default)
    {
        if (proposed.Start >= proposed.End) throw new ArgumentException("The effective interval must be nonempty.", nameof(proposed));
        if (proposed.EffectiveSlot is not Guid selected || selected == Guid.Empty)
            throw new ArgumentException("Availability requires a selected slot.", nameof(proposed));

        if (maxReservationQuota is < 0) return new("RESERVATION_QUOTA_CONFIGURATION_INVALID");

        var bookings = claims.Where(c => c.Id != proposed.Id).Append(proposed).ToArray();
        var horizon = evaluatedAt + occupancyProjection;
        var boundaries = Boundaries(proposed.Start, proposed.End, horizon, bookings, visits, unresolvedAllocations);
        foreach (var at in boundaries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var state = ObserveAt(proposed.Id, evaluatedAt, at, horizon, false, bookings, visits, unresolvedAllocations, cancellationToken);
            var decision = state.ForSlot(selected, maxReservationQuota);
            if (!decision.Allowed) return decision;
        }
        return new(null);
    }

    public static AvailabilityDecision EvaluatePhysicalOccupancy(Guid slotId, DateTimeOffset at,
        IReadOnlyList<CapacityDemand> commitments, IReadOnlyList<CapacityVisit> visits,
        IReadOnlyList<CapacityAllocation> unresolvedAllocations) =>
        ObserveAt(null, at, at, null, false, commitments, visits, unresolvedAllocations, default).ForSlot(slotId, null);

    public static AvailabilityCalculation Calculate(AvailabilityTarget target, IReadOnlyCollection<NamedCapacityResource> resources,
        IReadOnlyList<CapacityDemand> bookings, IReadOnlyList<CapacityVisit> visits,
        IReadOnlyList<CapacityAllocation> unresolved, int? categoryQuota, bool inventoryComplete, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var stay = target.EffectiveStay;
        if (target.VehicleType is not ("CAR" or "MOTORCYCLE") || target.TargetAt < target.EvaluatedAt ||
            stay is not null && stay.Start != target.TargetAt)
            throw new ArgumentException("Supply a supported category and a current or future target.", nameof(target));
        var ids = new HashSet<Guid>();
        var candidates = new List<NamedCapacityResource>();
        foreach (var resource in resources)
        {
            ct.ThrowIfCancellationRequested();
            if (resource.SlotId == Guid.Empty || !ids.Add(resource.SlotId))
                throw new ArgumentException("Candidate identities must be distinct and nonempty.", nameof(resources));
            if (resource.CompatibleCategories.Contains(target.VehicleType)) candidates.Add(resource);
        }

        visits = visits.Where(v => v.Entry <= target.EvaluatedAt).ToArray();
        var actual = visits.Where(v => v.Entry <= target.EvaluatedAt && v.Slot.HasValue)
            .Select(v => v.Slot!.Value).ToHashSet();
        DateTimeOffset? horizon = null;
        if (target.OccupancyValidity is { } validity && validity >= TimeSpan.Zero)
            horizon = validity > DateTimeOffset.MaxValue - target.EvaluatedAt
                ? DateTimeOffset.MaxValue : target.EvaluatedAt.ToUniversalTime().Add(validity);
        var point = target.TargetAt;
        var headroom = stay is null && point == target.EvaluatedAt && target.VehicleType == "CAR"
            ? new WalkInProtectionHeadroom(candidates, visits, point) : null;
        SlotAvailabilityAtInstant State(DateTimeOffset at, DateTimeOffset holdDecisionAt) => ObserveAt(null, holdDecisionAt, at,
            at == target.EvaluatedAt ? null : horizon, true, bookings, visits, unresolved, ct,
            target.VehicleType, headroom);
        var first = State(point, point);
        var intervalStart = stay is not null && point != target.EvaluatedAt &&
            bookings.Any(b => b.Status == "PENDING_PAYMENT") ? State(point, target.EvaluatedAt) : first;
        var rows = new ResourceAvailability[candidates.Count];
        for (var i = 0; i < rows.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            var resource = candidates[i];
            var compatible = stay is null ? (bool?)null : intervalStart.FreeForStay(resource, target, point);
            rows[i] = first.Project(resource, target, actual.Contains(resource.SlotId), compatible);
        }

        var unlocatedDuringStay = intervalStart.UnlocatedCommitment;
        int? remaining = categoryQuota ?? int.MaxValue;
        if (stay is not null)
        {
            void ApplyQuota(SlotAvailabilityAtInstant state)
            {
                if (categoryQuota is not int limit) return;
                if (limit < 0 || state.UncertainQuotaUsage) remaining = null;
                else if (remaining.HasValue) remaining = Math.Min(remaining.Value, Math.Max(0, limit - state.QuotaUsage));
            }
            ApplyQuota(intervalStart);
            foreach (var at in Boundaries(stay.Start, stay.End, horizon ?? stay.End, bookings, visits, unresolved))
            {
                if (at == point) continue;
                ct.ThrowIfCancellationRequested();
                var state = State(at, target.EvaluatedAt);
                ApplyQuota(state);
                unlocatedDuringStay |= state.UnlocatedCommitment;
                for (var i = 0; i < rows.Length; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var previous = rows[i].IntervalCompatible;
                    var next = state.FreeForStay(candidates[i], target, at);
                    // Preserve indeterminate discovery evidence across the entire interval.
                    bool? combined = previous is null || next is null ? null : previous.Value && next.Value;
                    if (previous != combined) rows[i] = rows[i] with { IntervalCompatible = combined };
                }
            }
        }

        int? generalCount = inventoryComplete && rows.All(r => r.GenerallyAvailable.HasValue) && !first.UnlocatedCommitment
            ? rows.Count(r => r.GenerallyAvailable == true) : null;
        int? bookable = inventoryComplete && stay is not null && remaining.HasValue &&
            rows.All(r => r.IntervalCompatible.HasValue) && !unlocatedDuringStay
            ? Math.Min(remaining.Value, rows.Count(r => r.IntervalCompatible == true)) : null;
        return new(target, rows, inventoryComplete, generalCount, bookable, headroom?.Count(generalCount, first.Uncertain));
    }

    private static IEnumerable<DateTimeOffset> Boundaries(DateTimeOffset start, DateTimeOffset end, DateTimeOffset horizon,
        IReadOnlyList<CapacityDemand> bookings, IReadOnlyList<CapacityVisit> visits,
        IReadOnlyList<CapacityAllocation>? unresolvedAllocations)
    {
        var allocations = bookings.SelectMany(c => c.Allocations ?? []).Concat(visits.SelectMany(v => v.Allocations ?? []))
            .Concat(unresolvedAllocations ?? []);
        // A named commitment can change at an allocation or scan boundary. The quota also changes
        // at booking boundaries, even for other slots at the same site.
        return bookings.SelectMany(c => new[] { c.Start, c.End })
            .Concat(allocations.SelectMany(a => new[] { a.Start, a.End, a.ScannedAt ?? a.Start }))
            .Concat(visits.Select(v => v.Entry)).Append(horizon).Append(start)
            .Where(at => start <= at && at < end).Distinct().Order();
    }

    private static SlotAvailabilityAtInstant ObserveAt(Guid? proposedId, DateTimeOffset evaluatedAt, DateTimeOffset at,
        DateTimeOffset? horizon, bool completeLifecycleFacts,
        IReadOnlyList<CapacityDemand> bookings, IReadOnlyList<CapacityVisit> visits,
        IReadOnlyList<CapacityAllocation>? unresolvedAllocations, CancellationToken ct,
        string? category = null, WalkInProtectionHeadroom? headroom = null)
    {
        var observations = visits.Where(v => v.Entry <= at || !completeLifecycleFacts && horizon is null)
            .Select(v => v.LocateAt(at)).Where(v => v.HasValue).Select(v => v.GetValueOrDefault()).ToArray();
        var occupantsBySlot = observations.Where(o => o.Visit.Slot.HasValue).ToLookup(o => o.Visit.Slot!.Value);
        var withinProjection = horizon is null || at < horizon;
        // Keep assignment witnesses available after the ordinary occupancy forecast ends.
        var relevant = observations;
        if (!withinProjection)
        {
            var assignedOwners = bookings.Where(b => b.Allocations?.Any(a =>
                a.ReservationId == b.Id && a.ActiveAt(at)) == true).Select(b => b.Id).ToHashSet();
            relevant = observations.Where(o => o.Visit.ReservationId is Guid owner && assignedOwners.Contains(owner) ||
                o.Visit.Allocations?.Any(a => a.ReservationId.HasValue && a.ActiveAt(at)) == true).ToArray();
        }
        var linked = relevant.ToLookup(v => v.Visit.ReservationId);
        var linkedClaims = new HashSet<Guid>();
        var state = new SlotAvailabilityAtInstant();
        foreach (var group in relevant.Where(v => v.Slot.HasValue).GroupBy(v => v.Slot!.Value))
            if (group.Skip(1).Any()) state.Uncertain.Add(group.Key);
        foreach (var observation in relevant.Where(v => v.Inconsistent))
            state.Uncertain.UnionWith(observation.Pins);
        foreach (var allocation in unresolvedAllocations ?? [])
            if (allocation.ActiveAt(at)) state.Uncertain.Add(allocation.Slot);

        foreach (var booking in bookings)
        {
            ct.ThrowIfCancellationRequested();
            var live = booking.Start <= at && at < booking.End;
            var effective = (booking.Allocations ?? []).Where(a => a.ActiveAt(at)).ToArray();
            var qualifies = completeLifecycleFacts ? booking.LiveAtDecision(evaluatedAt) : true;
            var countsQuota = completeLifecycleFacts ? booking.Category == category : booking.CountsQuota;
            bool? protection = completeLifecycleFacts && booking.ConfirmedEntitlement
                ? booking.AdvanceProtectionAt(at) : false;
            // Only a proven release, or a known claim outside its window, leaves a linked
            // unlocated entrant independently consuming capacity.
            var released = booking.Status == "CANCELLED" && booking.Slot is null;
            if (headroom is not null && countsQuota && effective.Length == 0 &&
                (released || booking.ConfirmedEntitlement && !live && protection == false))
            {
                var arrivals = linked[booking.Id].ToArray();
                if (arrivals.Length == 1 && !arrivals[0].Inconsistent && arrivals[0].Visit.Category == category)
                    headroom.ObserveUnrepresentedVisit(arrivals[0].Visit);
            }
            if (qualifies != true)
            {
                if (qualifies is null && live)
                {
                    if (booking.EffectiveSlot is Guid missing) state.Uncertain.Add(missing);
                    else if (countsQuota) state.UnlocatedCommitment = true;
                    if (countsQuota) state.UncertainQuotaUsage = true;
                }
                continue;
            }
            if (live && booking.EffectiveSlot.HasValue && countsQuota) state.QuotaUsage++;
            if (completeLifecycleFacts && booking.Status == "PENDING_PAYMENT" && at < booking.End &&
                booking.EffectiveSlot is Guid held) state.Pending.Add(held);
            var original = live || protection != false ? booking.EffectiveSlot : null;
            if (original is null && effective.Length == 0)
            {
                if (live && countsQuota) state.UnlocatedCommitment = true;
                if (protection != false && countsQuota)
                {
                    state.UnlocatedProtection = true;
                    headroom?.MissingLocation();
                }
                continue;
            }

            var attached = linked[booking.Id].ToArray();
            var observed = attached.FirstOrDefault();
            var pins = effective.Select(a => a.Slot).Distinct().ToArray();
            var slot = pins.Length == 1 ? pins[0] : original;
            // A different allocation cannot release the current claim without a corroborating scan.
            // An explicitly changed claim must agree with its allocation.
            var observedReplacement = effective.Any(a => a.ObservedAssignment(booking.Id, at) &&
                attached.Length == 1 && observed.Visit.Id == a.SessionId && observed.Visit.Slot == a.Slot);
            var conflictingClaim = original.HasValue && slot != original &&
                (!observedReplacement || booking.Slot.HasValue && booking.TargetSlot != booking.Slot);
            var assignmentConflict = pins.Length > 1 || conflictingClaim ||
                effective.Any(a => a.ReservationId.HasValue && a.ReservationId != booking.Id);
            // A live occupied pin and a physical visit for its owner on the same bay must identify
            // the same session, even after the commercial claim ends.
            var sessionConflict = attached.Length == 1 && effective.Any(a => a.Status == "OCCUPIED" &&
                a.ReservationId == booking.Id && a.Slot == observed.Visit.Slot &&
                a.SessionId is Guid sessionId && sessionId != observed.Visit.Id);
            if (sessionConflict && observed.Visit.Slot is Guid disputed)
                state.Allocated.Add(disputed);
            var inconsistent = assignmentConflict || sessionConflict ||
                attached.Length > 1 || attached.Length == 1 && (observed.Inconsistent ||
                observed.Visit.Category != booking.Category || observed.Slot.HasValue && slot.HasValue && observed.Slot != slot);

            if (headroom is not null && booking.ConfirmedEntitlement && (live || effective.Length > 0 || protection != false))
            {
                if (slot is Guid protectedSlot)
                {
                    var occupants = occupantsBySlot[protectedSlot];
                    var independent = occupants.Any(o => o.Visit.ReservationId != booking.Id);
                    var conflictingAdmission = attached.Length == 1 && observed.Visit.Slot is null &&
                        effective.Any(a => a.SessionId.HasValue && a.SessionId != observed.Visit.Id);
                    var identityUncertain = inconsistent || conflictingAdmission || state.Uncertain.Contains(protectedSlot) ||
                        (booking.Status == "PARKING" && independent && attached.Length == 0) ||
                        effective.Any(a => a.Status == "OCCUPIED" && (attached.Length != 1 ||
                            observed.Visit.Id != a.SessionId || observed.Visit.Slot != protectedSlot));
                    headroom.ObserveClaim(protectedSlot, booking, attached.Length == 1 ? observed.Visit : null,
                        identityUncertain, independent, protection);
                }
                else if (countsQuota) headroom.MissingLocation();
            }

            if (live || effective.Length > 0) linkedClaims.Add(booking.Id);
            if (inconsistent)
            {
                var uncertainty = live || effective.Length > 0 ? state.Uncertain : state.ProtectionUnknown;
                if (original is Guid originalSlot) uncertainty.Add(originalSlot);
                uncertainty.UnionWith(pins);
                foreach (var observation in attached) uncertainty.UnionWith(observation.Pins);
            }
            // A wrong physical observation fences the decision while leaving an unambiguous assignment intact.
            if (!assignmentConflict && booking.Id != proposedId && (slot ?? observed.Slot) is Guid claimed)
            {
                if (live) state.Commercial.Add(claimed);
                if (live && booking.Status == "PENDING_PAYMENT") state.Pending.Add(claimed);
                if (!inconsistent && (live || effective.Length > 0)) state.Claimed.Add(claimed);
                if (protection == true) state.Protected.Add(claimed);
                if (protection is null) state.ProtectionUnknown.Add(claimed);
                if (effective.Length > 0)
                {
                    state.Allocated.Add(claimed);
                    if (!inconsistent && booking.ConfirmedEntitlement && effective.Any(a => a.ReservationId == booking.Id &&
                        (a.Status == "RESERVED" || observedReplacement)) &&
                        !occupantsBySlot[claimed].Any(o => o.Visit.ReservationId != booking.Id))
                        state.ReservedAssignment.Add(claimed);
                }
            }
        }

        foreach (var observation in observations)
        {
            if (observation.Slot is not Guid occupied) continue;
            if (withinProjection && observation.Visit.Slot is Guid physical) state.Occupied.Add(physical);
            var hasAllocation = observation.Visit.Allocations?.Any(a => a.ReservationId.HasValue && a.ActiveAt(at)) == true;
            if (!withinProjection && !hasAllocation) continue;
            if (observation.Visit.ReservationId is Guid owner && linkedClaims.Contains(owner)) continue;
            state.GuardOccupied.Add(occupied);
            if (completeLifecycleFacts && hasAllocation) state.Uncertain.Add(occupied);
        }
        return state;
    }
}
