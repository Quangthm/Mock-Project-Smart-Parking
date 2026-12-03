using System.Text.Json;
using MediatR;
using SmartParking.Contracts.AccountAccess;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Application.Reservations;

public sealed class ProcessCancellationSignalHandler(
    IReservationCancellationRequestRepository requests,
    IReservationBookingRepository bookings,
    IReservationAvailabilityRepository availability,
    IReservationPolicyRepository policies,
    IParkingSessionRepository sessions,
    ISlotAllocationRepository allocations,
    IOperationsConcurrency concurrency,
    IUnitOfWork work,
    IAccountAccessRequester accounts,
    IReservationFactsPublisher facts,
    ICancellationMessages? messages = null) : IRequestHandler<ProcessCancellationSignal, string>
{
    public async Task<string> Handle(ProcessCancellationSignal command, CancellationToken ct)
    {
        await using var transaction = await work.BeginTransactionAsync(ct);
        var request = await requests.LockAsync(command.RequestId, ct);
        if (request is null || request.State is not ("CHECKING" or "FINALIZING"))
            return "TERMINAL";

        var now = await bookings.DatabaseNowAsync(ct);
        if (now >= request.OverallDeadline)
        {
            request.Expire(now);
            await work.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return request.State;
        }

        if (request.State == "CHECKING")
        {
            switch (command.Signal)
            {
                case StartCancellationAdmission:
                    await accounts.RequestAsync(new AccountAccessRequestV1(
                        request.Id,
                        request.AttemptId,
                        1,
                        request.UserId,
                        request.AccountId,
                        "driver",
                        request.Operation,
                        request.AdmittedAt,
                        request.OverallDeadline,
                        request.OverallDeadline), ct);
                    break;

                case AccountAccessDecisionV1 decision when
                    decision.WorkflowId == request.Id &&
                    decision.UserId == request.UserId &&
                    decision.AccountId == request.AccountId &&
                    decision.Role == "driver" &&
                    decision.Operation == request.Operation:
                    if (request.AccountCheck == "PENDING" &&
                        decision.AttemptId == request.AttemptId &&
                        decision.AttemptNumber == 1 &&
                        decision.Code != (decision.Allowed ? "ALLOWED" : "CURRENT_ACCESS_DENIED"))
                    {
                        request.FailDependency("ACCOUNT_RESPONSE_INVALID", now);
                    }
                    else
                    {
                        request.AcceptAccountDecision(
                            decision.AttemptId,
                            decision.AttemptNumber,
                            decision.DecisionId,
                            decision.DecidedAt,
                            decision.Allowed,
                            now);
                    }

                    if (request.State == "FINALIZING")
                    {
                        await (messages ?? throw new InvalidOperationException("Cancellation Saga messaging is disabled."))
                            .RequestFinalizationAsync(request.Id, ct);
                    }
                    break;
            }
        }
        else if (request.State == "FINALIZING" && command.Signal is FinalizeCancellationCommand)
        {
            await FinalizeAsync(request, now, ct);
        }

        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return request.State;
    }

    private async Task FinalizeAsync(ReservationCancellationRequest request, DateTimeOffset now, CancellationToken ct)
    {
        if (request.AccountCheck != "SUCCEEDED" || request.DecisionId is null)
        {
            request.FailDependency("AUTHORIZATION_GATE_MISSING", now);
            return;
        }

        // Canonical lock order: Account -> Site -> Vehicle to prevent deadlocks and serialize vs CheckIn/Payment/Expiry.
        await availability.LockAccountAsync(request.AccountId, ct);
        var meta = await bookings.FindBookingAsync(request.ReservationId, ct);
        if (meta is null || meta.AccountId != request.AccountId)
        {
            request.Reject("RESERVATION_NOT_FOUND", now);
            return;
        }

        await concurrency.LockSiteAsync(meta.SiteId, ct);
        if (!string.IsNullOrWhiteSpace(meta.NormalizedPlate))
            await concurrency.LockVehicleAsync(meta.NormalizedPlate, ct);

        var booking = await bookings.FindForUpdateAsync(meta.TenantId, meta.SiteId, meta.Id, ct);
        if (booking is null || booking.AccountId != request.AccountId)
        {
            request.Reject("RESERVATION_NOT_FOUND", now);
            return;
        }

        if (booking.Status == "CANCELLED")
        {
            var existing = await requests.FindEvidenceByReservationAsync(booking.Id, ct);
            request.CompleteCancelled(
                existing?.Reason ?? request.ResolvedReason ?? "VOLUNTARY",
                request.RefundRequested,
                existing?.RestrictedUntil,
                now);
            return;
        }

        var activeSession = await sessions.FindByReservationAsync(booking.TenantId, booking.SiteId, booking.Id, active: true, ct);
        if (booking.Status == "PARKING" || activeSession is not null)
        {
            request.Reject("CANNOT_CANCEL_PARKING", now);
            return;
        }

        if (booking.Status is not ("PENDING_PAYMENT" or "CONFIRMED" or "ALLOCATED"))
        {
            request.Reject("RESERVATION_NOT_CANCELLABLE", now);
            return;
        }

        var evaluation = CancellationEligibilityEvaluator.Evaluate(booking, hasActivePhysicalSession: false, now);
        var resolvedReason = request.RequestedMode == "FACILITY_FAILURE" && evaluation.FacilityFailureEligible
            ? "FACILITY_FAILURE"
            : "VOLUNTARY";

        var releasedSlotId = booking.ActiveClaimSlotId ?? booking.TargetSlotId;
        booking.Cancel(now);

        var activeAllocations = await allocations.FindActiveForVisitAsync(booking.TenantId, booking.SiteId, Guid.Empty, booking.Id, ct);
        foreach (var allocation in activeAllocations)
        {
            if (allocation.AllocationStatus == "RESERVED")
                allocation.Release(now);
        }

        var revisions = await policies.ReadEffectiveAsync(booking.TenantId, booking.SiteId, now, ct);
        var policy = ReservationPolicyResolver.ResolveForSite(revisions, booking.TenantId, booking.SiteId);
        var priorCancellations = await availability.ReadCancellationsAsync(booking.AccountId, now.AddDays(-2), now, ct);
        var restrictedUntil = CancellationRestrictionCalculator.Compute(now, resolvedReason, booking.Id, priorCancellations, policy);

        var policySnapshot = string.IsNullOrWhiteSpace(booking.AcceptedOperationalPolicySnapshot)
            ? JsonSerializer.Serialize(policy)
            : booking.AcceptedOperationalPolicySnapshot;

        requests.AddEvidence(ReservationCancellationEvidence.Record(
            Guid.NewGuid(),
            booking.Id,
            booking.AccountId,
            now,
            resolvedReason,
            restrictedUntil,
            policySnapshot));

        var refundRequested = false;
        if (booking.DepositAmount is > 0 &&
            booking.CollectionId is Guid collectionId &&
            booking.PaymentOrderId is Guid paymentOrderId &&
            booking.QuoteId is Guid quoteId)
        {
            var refundEligible = resolvedReason == "FACILITY_FAILURE" ||
                                 now < booking.ExpectedStartTime.AddMinutes(-CancellationEligibilityEvaluator.VoluntaryRefundCutoffMinutes);
            if (refundEligible)
            {
                var dispositionReason = resolvedReason == "FACILITY_FAILURE"
                    ? "FACILITY_FAILURE_CANCELLATION"
                    : "VOLUNTARY_CANCELLATION";
                await facts.RequestDispositionAsync(new(
                    booking.Id,
                    booking.AccountId,
                    booking.TenantId,
                    booking.SiteId,
                    quoteId,
                    paymentOrderId,
                    collectionId,
                    null,
                    booking.DepositAmount.Value,
                    booking.Currency!,
                    dispositionReason), ct);
                refundRequested = true;
            }
        }

        if (releasedSlotId is Guid slotId)
        {
            if (booking.RequestId is Guid workflowId && booking.HoldExpiresAt is DateTimeOffset holdExpiresAt)
            {
                await facts.HoldChangedAsync(new(
                    Guid.NewGuid(),
                    now,
                    workflowId,
                    booking.Id,
                    booking.AccountId,
                    booking.TenantId,
                    booking.SiteId,
                    slotId,
                    booking.ExpectedStartTime,
                    booking.ClaimEndTime ?? booking.ExpectedEndTime,
                    holdExpiresAt,
                    booking.Status,
                    booking.Version + 1), ct);
            }
            else
            {
                await facts.AvailabilityChangedAsync(new(
                    Guid.NewGuid(),
                    now,
                    booking.TenantId,
                    booking.SiteId,
                    slotId,
                    booking.ExpectedStartTime,
                    booking.ClaimEndTime ?? booking.ExpectedEndTime,
                    booking.Status), ct);
            }
        }

        request.CompleteCancelled(resolvedReason, refundRequested, restrictedUntil, now);
    }
}
