namespace SmartParking.OperationService.Domain.Reservations;

public static class ReservationAvailability
{
    // The read-side family limit is also checked by the bounded SQL reader before mapping.
    public const int AdvisoryFactLimit = 2048;

    // Null means that an ordinary admission may still need headroom at this point.
    // The reader uses the same decision when selecting linked reservation owners.
    public static bool? ProjectsOrdinaryCarDemand(AvailabilityTarget target)
    {
        if (target.VehicleType != "CAR" || target.IsInterval) return false;
        if (target.Purpose == AvailabilityEvaluationPurpose.Current) return true;
        return target.ProjectionHorizon() is { } cutoff ? target.TargetAt < cutoff : null;
    }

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
        IReadOnlyList<CapacityAllocation> unresolved, int? categoryQuota, AvailabilityCoverage coverage, CancellationToken ct,
        IEnumerable<Guid>? visibleSlotIds = null)
    {
        ct.ThrowIfCancellationRequested();
        bool interval = target.IsInterval;
        var stay = target.EffectiveStay;
        target.Validate();
        if (target.TargetAt < target.EvaluatedAt)
            return new(target, [], false, AvailabilityMeasure.Unknown,
                interval || target.VehicleType != "CAR" ? AvailabilityMeasure.Inapplicable : AvailabilityMeasure.Unknown,
                interval ? AvailabilityMeasure.Unknown : AvailabilityMeasure.Inapplicable);

        var ids = new HashSet<Guid>();
        var candidates = new List<NamedCapacityResource>();
        foreach (var resource in resources)
        {
            ct.ThrowIfCancellationRequested();
            if (resource.SlotId == Guid.Empty || !ids.Add(resource.SlotId))
                throw new ArgumentException("Candidate identities must be distinct and nonempty.", nameof(resources));
            if (resource.CompatibleCategories.Any(c => c is not ("CAR" or "MOTORCYCLE")))
                throw new ArgumentException("Unsupported resource category.", nameof(resources));
            if (resource.CompatibleCategories.Count == 0 || resource.CompatibleCategories.Contains(target.VehicleType))
                candidates.Add(resource);
        }

        if (bookings.Count > AdvisoryFactLimit || !DistinctIds(bookings.Select(b => b.Id)) || bookings.Any(b =>
            b.Start >= b.End || b.Slot == Guid.Empty || b.TargetSlot == Guid.Empty))
            coverage &= ~AvailabilityCoverage.Reservations;
        if (visits.Count > AdvisoryFactLimit || !DistinctIds(visits.Select(v => v.Id)) ||
            visits.Any(v => v.Entry > target.EvaluatedAt || v.Slot == Guid.Empty))
            coverage &= ~(AvailabilityCoverage.Visits | AvailabilityCoverage.Admissions);
        if (!coverage.HasFlag(AvailabilityCoverage.Visits)) visits = [];
        if (!coverage.HasFlag(AvailabilityCoverage.Reservations)) bookings = [];
        if (!coverage.HasFlag(AvailabilityCoverage.Allocations) || !ValidAllocations(bookings, visits, unresolved))
        {
            coverage &= ~AvailabilityCoverage.Allocations;
            unresolved = [];
            bookings = bookings.Select(b => b with { Allocations = null }).ToArray();
            visits = visits.Select(v => v with { Allocations = null }).ToArray();
        }
        var actual = visits.Where(v => v.Slot.HasValue).Select(v => v.Slot!.Value).ToHashSet();
        var horizon = target.ProjectionHorizon();
        var point = target.TargetAt;
        var headroom = !interval && target.VehicleType == "CAR"
            ? new WalkInProtectionHeadroom(candidates, visits, bookings, target)
            : null;
        SlotAvailabilityAtInstant State(DateTimeOffset at, DateTimeOffset holdDecisionAt) =>
            ObserveAt(null, holdDecisionAt, at,
                at == target.EvaluatedAt && target.Purpose != AvailabilityEvaluationPurpose.FuturePoint ? null : horizon,
                true, bookings, visits, unresolved, ct, target.VehicleType, headroom,
                visitsComplete: coverage.HasFlag(AvailabilityCoverage.Visits));

        var first = State(point, point);
        var intervalStart = interval && point != target.EvaluatedAt && bookings.Any(b => b.Status == "PENDING_PAYMENT")
            ? State(point, target.EvaluatedAt) : first;
        var rows = new ResourceAvailability[candidates.Count];
        for (var i = 0; i < rows.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            var resource = candidates[i];
            bool? compatible = interval ? intervalStart.Free(resource, target, point, true, coverage) : null;
            if (compatible == true && stay is null) compatible = null;
            rows[i] = first.Project(resource, target, actual.Contains(resource.SlotId), compatible, coverage);
        }

        var general = Count(rows.Select(r => r.GenerallyAvailable), coverage.HasFlag(AvailabilityCoverage.PointStock),
            coverage.HasFlag(AvailabilityCoverage.Operational));
        var walkIn = headroom?.Count(general, first.Uncertain, coverage, unresolved, point) ?? AvailabilityMeasure.Inapplicable;
        var bookable = AvailabilityMeasure.Inapplicable;
        if (interval)
        {
            int quotaLower = int.MaxValue, quotaUpper = int.MaxValue;
            bool quotaKnown = coverage.HasFlag(AvailabilityCoverage.Quota) && categoryQuota is not < 0;
            void ApplyQuota(SlotAvailabilityAtInstant state)
            {
                if (!quotaKnown || categoryQuota.HasValue && !coverage.HasFlag(AvailabilityCoverage.Reservations))
                    quotaLower = 0;
                if (!quotaKnown || categoryQuota is not int cap) return;
                quotaUpper = Math.Min(quotaUpper, Math.Max(0, cap - state.QuotaUsage));
                quotaLower = Math.Min(quotaLower, Math.Max(0, cap - state.QuotaUsage - state.PossibleAdditionalQuotaUsage));
            }
            ApplyQuota(intervalStart);
            if (stay is not null)
            {
                foreach (var at in Boundaries(point, stay.End, horizon ?? stay.End, bookings, visits, unresolved))
                {
                    if (at == point) continue;
                    ct.ThrowIfCancellationRequested();
                    var state = State(at, target.EvaluatedAt);
                    ApplyQuota(state);
                    for (var i = 0; i < rows.Length; i++)
                    {
                        ct.ThrowIfCancellationRequested();
                        var previous = rows[i].IntervalCompatible;
                        if (previous == false) continue;
                        var next = state.Free(candidates[i], target, at, true, coverage);
                        if (next != true) rows[i] = rows[i] with { IntervalCompatible = next };
                    }
                }
            }
            bool completeStock = coverage.HasFlag(AvailabilityCoverage.StayStock);
            int possible = completeStock ? rows.Count(r => r.IntervalCompatible != false) : int.MaxValue;
            int upper = Math.Min(possible, quotaUpper);
            int lower = Math.Min(rows.Count(r => r.IntervalCompatible == true), quotaLower);
            if (target.BookingWindowAllowed == false || upper == 0) bookable = AvailabilityMeasure.Known(0);
            else if (target.BookingWindowAllowed != true || stay is null) bookable = AvailabilityMeasure.Unknown;
            else if (lower == upper) bookable = AvailabilityMeasure.Known(lower);
            else if (lower > 0 || completeStock && quotaKnown && coverage.HasFlag(AvailabilityCoverage.Operational))
                bookable = AvailabilityMeasure.AtLeast(lower);
            else bookable = AvailabilityMeasure.Unknown;
        }
        return new(target, rows, coverage.HasFlag(interval ? AvailabilityCoverage.StayStock : AvailabilityCoverage.PointStock),
            general, walkIn, bookable)
        {
            OccupationObservations = visibleSlotIds is null ? [] : visibleSlotIds.Select(id =>
            {
                ct.ThrowIfCancellationRequested();
                return first.ProjectOccupation(id, target, actual.Contains(id), coverage);
            }).ToArray()
        };
    }

    private static bool ValidAllocations(IReadOnlyList<CapacityDemand> bookings, IReadOnlyList<CapacityVisit> visits,
        IReadOnlyList<CapacityAllocation> unresolved)
    {
        // A row can appear in both indexes. Bound each population before combining them,
        // then count distinct normalized evidence across owners, sessions and orphan pins.
        if (unresolved.Count > AdvisoryFactLimit || bookings.Sum(b => (long)(b.Allocations?.Count ?? 0)) > AdvisoryFactLimit ||
            visits.Sum(v => (long)(v.Allocations?.Count ?? 0)) > AdvisoryFactLimit) return false;
        var allocations = bookings.SelectMany(b => b.Allocations ?? []).Concat(visits.SelectMany(v => v.Allocations ?? []))
            .Concat(unresolved).ToHashSet();
        return allocations.Count <= AdvisoryFactLimit && allocations.All(a => a.Slot != Guid.Empty && a.Start < a.End);
    }

    private static bool DistinctIds(IEnumerable<Guid> ids)
    {
        var seen = new HashSet<Guid>();
        return ids.All(id => id != Guid.Empty && seen.Add(id));
    }

    private static AvailabilityMeasure Count(IEnumerable<bool?> values, bool completeStock, bool boundedFacts)
    {
        int free = 0;
        bool uncertain = false;
        foreach (var value in values)
        {
            if (value == true) free++;
            uncertain |= value is null;
        }
        if (completeStock && !uncertain) return AvailabilityMeasure.Known(free);
        return free > 0 || completeStock && boundedFacts ? AvailabilityMeasure.AtLeast(free) : AvailabilityMeasure.Unknown;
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
        string? category = null, WalkInProtectionHeadroom? headroom = null, bool visitsComplete = true)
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
            if (allocation.ActiveAt(at))
            {
                state.Uncertain.Add(allocation.Slot);
                if (completeLifecycleFacts) state.AllocationUnknown.Add(allocation.Slot);
            }

        foreach (var booking in bookings)
        {
            ct.ThrowIfCancellationRequested();
            var live = booking.Start <= at && at < booking.End;
            var effective = (booking.Allocations ?? []).Where(a => a.ActiveAt(at)).ToArray();
            var qualifies = completeLifecycleFacts ? booking.LiveAtDecision(evaluatedAt) : true;
            if (completeLifecycleFacts && booking.Status == "PENDING_PAYMENT" &&
                (booking.CreatedAt is null || booking.CreatedAt == default(DateTimeOffset))) qualifies = null;
            var countsQuota = completeLifecycleFacts ? booking.Category == category : booking.CountsQuota;
            var unknownCategory = completeLifecycleFacts && booking.Category is not ("CAR" or "MOTORCYCLE");
            if (unknownCategory && qualifies != false && live) state.PossibleAdditionalQuotaUsage++;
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
                // A released entitlement or indeterminate hold cannot corroborate an active pin.
                // Fence the issued pin until its own end without resurrecting the booking.
                foreach (var pin in effective)
                {
                    state.Uncertain.Add(pin.Slot);
                    state.AllocationUnknown.Add(pin.Slot);
                }
                if (qualifies is null && live)
                {
                    if (booking.EffectiveSlot is Guid missing) state.Uncertain.Add(missing);
                    else if (countsQuota || unknownCategory) state.UnlocatedCommitment = true;
                    if (countsQuota) state.PossibleAdditionalQuotaUsage++;
                }
                continue;
            }
            if (live && countsQuota && (completeLifecycleFacts || booking.EffectiveSlot.HasValue)) state.QuotaUsage++;
            if (completeLifecycleFacts && booking.Status == "PENDING_PAYMENT" && at < booking.End &&
                booking.EffectiveSlot is Guid held) state.Pending.Add(held);
            var original = live || protection != false ? booking.EffectiveSlot : null;
            if (original is null && effective.Length == 0)
            {
                if (live && (countsQuota || unknownCategory)) state.UnlocatedCommitment = true;
                if (protection != false && (countsQuota || unknownCategory))
                {
                    state.UnlocatedProtection = true;
                }
                if ((countsQuota || unknownCategory) && booking.ConfirmedEntitlement && (live || protection != false))
                    headroom?.MissingLocation(booking.Id);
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
            var uncorroboratedOccupancy = completeLifecycleFacts && effective.Any(a => a.Status == "OCCUPIED" &&
                (attached.Length != 1 || a.SessionId != observed.Visit.Id || a.Slot != observed.Visit.Slot ||
                 !a.ObservedAssignment(booking.Id, at)));
            var inconsistent = assignmentConflict || sessionConflict || uncorroboratedOccupancy ||
                attached.Length > 1 || attached.Length == 1 && (observed.Inconsistent ||
                observed.Visit.Category != booking.Category || observed.Slot.HasValue && slot.HasValue && observed.Slot != slot);

            if (headroom is not null && booking.ConfirmedEntitlement && (live || effective.Length > 0 || protection != false))
            {
                if (slot is Guid protectedSlot)
                {
                    var occupants = occupantsBySlot[protectedSlot];
                    var independent = headroom.OrdinaryDemand != false && occupants.Any(o => o.Visit.ReservationId != booking.Id);
                    var conflictingAdmission = attached.Length == 1 && observed.Visit.Slot is null &&
                        effective.Any(a => a.SessionId.HasValue && a.SessionId != observed.Visit.Id);
                    var identityUncertain = inconsistent || conflictingAdmission || state.Uncertain.Contains(protectedSlot) ||
                        (booking.Status == "PARKING" && independent && attached.Length == 0);
                    if (observedReplacement && !identityUncertain)
                        headroom.ObserveOccupiedAssignment(protectedSlot, booking.Id);
                    headroom.ObserveClaim(protectedSlot, booking, attached.Length == 1 ? observed.Visit : null,
                        identityUncertain, independent, protection, live || effective.Length > 0 || protection == true);
                }
                else if (countsQuota || unknownCategory) headroom.MissingLocation(booking.Id);
            }

            if (live || effective.Length > 0) linkedClaims.Add(booking.Id);
            if (inconsistent)
            {
                var uncertainty = live || effective.Length > 0 ? state.Uncertain : state.ProtectionUnknown;
                if (original is Guid originalSlot) uncertainty.Add(originalSlot);
                uncertainty.UnionWith(pins);
                if (completeLifecycleFacts && assignmentConflict) state.AllocationUnknown.UnionWith(pins);
                foreach (var observation in attached) uncertainty.UnionWith(observation.Pins);
            }
            // Without visits, only the reservation's own named bay can establish a blocker.
            // A conflicting pin or an assignment that needs a scan has no corroborating witness.
            if (!visitsComplete && (original is null || slot != original || inconsistent)) continue;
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
