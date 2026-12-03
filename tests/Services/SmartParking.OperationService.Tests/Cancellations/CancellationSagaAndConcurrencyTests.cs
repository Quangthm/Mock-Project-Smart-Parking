using Microsoft.Extensions.Options;
using SmartParking.Contracts.AccountAccess;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Tests.Cancellations;

public sealed class CancellationSagaAndConcurrencyTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static (CancellationTestHarness Harness, Guid UserId, Guid AccountId, ReservationRow Booking, SlotAllocationRow Allocation)
        SetupConfirmedBooking(DateTimeOffset start, decimal deposit = 50_000m, bool collected = true)
    {
        var harness = new CancellationTestHarness();
        var userId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var slotId = Guid.NewGuid();
        harness.SeedDefaultPolicy(tenantId, siteId);

        var booking = ReservationRow.PrepareQuote(
            Guid.NewGuid(), accountId, "51A12345", tenantId, siteId, slotId, "PAYOS",
            start, start.AddHours(2), start.AddHours(2),
            harness.ClockNow.AddMinutes(-10),
            deposit == 0 ? null : harness.ClockNow.AddMinutes(5),
            deposit, deposit == 0 ? 0m : 0m, deposit, "VND", "{}", Guid.NewGuid(),
            harness.ClockNow.AddMinutes(5), "t1", "c0", false);

        if (deposit > 0 && collected)
        {
            booking.BindCollection(Guid.NewGuid(), Guid.NewGuid(), "verified");
            booking.ConfirmPaid(harness.ClockNow.AddMinutes(-5));
        }
        else if (deposit == 0)
        {
            booking.ConfirmZeroAdmission(harness.ClockNow.AddMinutes(-5));
        }

        harness.Bookings.Add(booking);
        var allocation = new SlotAllocationRow
        {
            Id = Guid.NewGuid(),
            ReservationId = booking.Id,
            TenantId = tenantId,
            SiteId = siteId,
            SlotId = slotId,
            AllocatedStartTime = start,
            AllocatedEndTime = start.AddHours(2),
            AllocationStatus = "RESERVED",
            CreatedAt = harness.ClockNow.AddMinutes(-5)
        };
        harness.Allocations.Add(allocation);
        return (harness, userId, accountId, booking, allocation);
    }

    private static TestActor Actor(Guid userId, Guid accountId) => new(userId, accountId, "driver");

    private static AdmitCancellationRequestHandler CreateAdmitHandler(CancellationTestHarness h, Guid userId, Guid accountId) =>
        new(Actor(userId, accountId), h, h, h, h, Options.Create(new ReservationAdmissionOptions { OverallTimeoutSeconds = 15 }));

    private static ProcessCancellationSignalHandler CreateSignalHandler(CancellationTestHarness h) =>
        new(h, h, h, h, h, h, h, h, h, h.FactsProxy.Target, h);

    private static IReadOnlyList<dynamic> Dispositions(CancellationTestHarness h) =>
        h.FactsProxy.Calls
            .Where(c => c.Method == nameof(IReservationFactsPublisher.RequestDispositionAsync))
            .Select(c => (dynamic)c.Payload)
            .ToArray();

    private sealed record TestActor(Guid? UserId, Guid? AccountId, string? Role) : ICurrentActor;

    [Fact]
    public async Task AdmitDoesNotCancelBeforeAllowed_AndDenialLeavesBookingUsable()
    {
        var (h, userId, accountId, booking, allocation) = SetupConfirmedBooking(new(2026, 12, 2, 14, 0, 0, TimeSpan.Zero));
        var admit = CreateAdmitHandler(h, userId, accountId);
        var signal = CreateSignalHandler(h);
        var key = Guid.NewGuid();

        var receipt = await admit.Handle(new(booking.Id, key, new("VOLUNTARY")), Ct);
        Assert.Equal("CHECKING", receipt.State);
        Assert.Equal("CONFIRMED", booking.Status);
        Assert.Equal("RESERVED", allocation.AllocationStatus);
        Assert.Empty(Dispositions(h));
        Assert.Empty(h.CancellationEvidences);

        // Idempotent replay returns same receipt without creating a second request; reused key with different mode fails 409.
        var replay = await admit.Handle(new(booking.Id, key, new("VOLUNTARY")), Ct);
        Assert.Equal(receipt.CancellationRequestId, replay.CancellationRequestId);
        var mismatch = await Assert.ThrowsAsync<ReservationGateException>(() =>
            admit.Handle(new(booking.Id, key, new("FACILITY_FAILURE")), Ct));
        Assert.Equal(409, mismatch.StatusCode);

        // Start Saga -> sends CANCEL_OWN_RESERVATION request to UserService.
        Assert.Equal("CHECKING", await signal.Handle(new(receipt.CancellationRequestId, new StartCancellationAdmission(receipt.CancellationRequestId)), Ct));
        var authReq = Assert.Single(h.AccountRequests);
        Assert.Equal("CANCEL_OWN_RESERVATION", authReq.Operation);

        // UserService denies -> booking remains CONFIRMED and usable.
        var denied = new AccountAccessDecisionV1(Guid.NewGuid(), authReq.WorkflowId, authReq.AttemptId, 1,
            userId, accountId, "driver", "CANCEL_OWN_RESERVATION", h.ClockNow, false, "CURRENT_ACCESS_DENIED");
        Assert.Equal("DENIED", await signal.Handle(new(receipt.CancellationRequestId, denied), Ct));
        Assert.Equal("CONFIRMED", booking.Status);
        Assert.Equal("RESERVED", allocation.AllocationStatus);
        Assert.Empty(Dispositions(h));
    }

    [Fact]
    public async Task AllowedBeforeCutoff_CancelsOnce_ReleasesClaimOnce_AndRequestsVerifiedRefund()
    {
        var (h, userId, accountId, booking, allocation) = SetupConfirmedBooking(new(2026, 12, 2, 14, 0, 0, TimeSpan.Zero));
        var admit = CreateAdmitHandler(h, userId, accountId);
        var signal = CreateSignalHandler(h);

        var receipt = await admit.Handle(new(booking.Id, Guid.NewGuid()), Ct);
        await signal.Handle(new(receipt.CancellationRequestId, new StartCancellationAdmission(receipt.CancellationRequestId)), Ct);
        var authReq = Assert.Single(h.AccountRequests);
        var allowed = new AccountAccessDecisionV1(Guid.NewGuid(), authReq.WorkflowId, authReq.AttemptId, 1,
            userId, accountId, "driver", "CANCEL_OWN_RESERVATION", h.ClockNow, true, "ALLOWED");

        Assert.Equal("FINALIZING", await signal.Handle(new(receipt.CancellationRequestId, allowed), Ct));
        Assert.Single(h.RequestedFinalizations);

        Assert.Equal("CANCELLED", await signal.Handle(new(receipt.CancellationRequestId, new FinalizeCancellationCommand(receipt.CancellationRequestId)), Ct));
        Assert.Equal("CANCELLED", booking.Status);
        Assert.Null(booking.ActiveClaimSlotId);
        Assert.Equal("RELEASED", allocation.AllocationStatus);
        Assert.Single(h.CancellationEvidences);
        var disposition = Assert.Single(Dispositions(h));
        Assert.Equal(50_000m, (decimal)disposition.Amount);
        Assert.Equal("VOLUNTARY_CANCELLATION", (string)disposition.Reason);

        // Duplicate finalization does not double-count or send duplicate disposition.
        Assert.Equal("TERMINAL", await signal.Handle(new(receipt.CancellationRequestId, new FinalizeCancellationCommand(receipt.CancellationRequestId)), Ct));
        Assert.Single(h.CancellationEvidences);
        Assert.Single(Dispositions(h));
    }

    [Fact]
    public async Task VoluntaryWithin15Minutes_CancelsWithoutSendingRefundDisposition()
    {
        var start = new DateTimeOffset(2026, 12, 2, 10, 10, 0, TimeSpan.Zero); // 10m away from ClockNow 10:00
        var (h, userId, accountId, booking, _) = SetupConfirmedBooking(start, deposit: 50_000m, collected: true);
        var admit = CreateAdmitHandler(h, userId, accountId);
        var signal = CreateSignalHandler(h);

        var receipt = await admit.Handle(new(booking.Id, Guid.NewGuid()), Ct);
        await signal.Handle(new(receipt.CancellationRequestId, new StartCancellationAdmission(receipt.CancellationRequestId)), Ct);
        var authReq = Assert.Single(h.AccountRequests);
        await signal.Handle(new(receipt.CancellationRequestId, new AccountAccessDecisionV1(
            Guid.NewGuid(), authReq.WorkflowId, authReq.AttemptId, 1,
            userId, accountId, "driver", "CANCEL_OWN_RESERVATION", h.ClockNow, true, "ALLOWED")), Ct);
        await signal.Handle(new(receipt.CancellationRequestId, new FinalizeCancellationCommand(receipt.CancellationRequestId)), Ct);

        Assert.Equal("CANCELLED", booking.Status);
        Assert.Empty(Dispositions(h));
    }

    [Fact]
    public async Task RaceWithActualCheckIn_ParkingWinsAndCancellationRejectsCleanly()
    {
        var (h, userId, accountId, booking, _) = SetupConfirmedBooking(new(2026, 12, 2, 14, 0, 0, TimeSpan.Zero));
        var admit = CreateAdmitHandler(h, userId, accountId);
        var signal = CreateSignalHandler(h);

        var receipt = await admit.Handle(new(booking.Id, Guid.NewGuid()), Ct);
        await signal.Handle(new(receipt.CancellationRequestId, new StartCancellationAdmission(receipt.CancellationRequestId)), Ct);
        var authReq = Assert.Single(h.AccountRequests);
        await signal.Handle(new(receipt.CancellationRequestId, new AccountAccessDecisionV1(
            Guid.NewGuid(), authReq.WorkflowId, authReq.AttemptId, 1,
            userId, accountId, "driver", "CANCEL_OWN_RESERVATION", h.ClockNow, true, "ALLOWED")), Ct);

        // Concurrent gate check-in transitions booking to PARKING before cancellation finalizes!
        booking.EnterParking();
        h.Sessions.Add(new ParkingSessionRow
        {
            Id = Guid.NewGuid(), ReservationId = booking.Id, TenantId = booking.TenantId, SiteId = booking.SiteId,
            AccountId = accountId, EntryTime = h.ClockNow, SessionStatus = "ACTIVE", CreatedAt = h.ClockNow
        });

        Assert.Equal("REJECTED", await signal.Handle(new(receipt.CancellationRequestId, new FinalizeCancellationCommand(receipt.CancellationRequestId)), Ct));
        Assert.Equal("PARKING", booking.Status);
        Assert.Empty(h.CancellationEvidences);
        Assert.Empty(Dispositions(h));
        var status = await new ReadCancellationReceiptHandler(Actor(userId, accountId), h)
            .Handle(new(receipt.CancellationRequestId), Ct);
        Assert.Equal("CANNOT_CANCEL_PARKING", status.OutcomeCode);
    }

    [Fact]
    public async Task CrossAccountReadsAndAdmissionsReturn404()
    {
        var (h, _, _, booking, _) = SetupConfirmedBooking(new(2026, 12, 2, 14, 0, 0, TimeSpan.Zero));
        var strangerUser = Guid.NewGuid();
        var strangerAccount = Guid.NewGuid();
        var eligibility = new CheckCancellationEligibilityHandler(Actor(strangerUser, strangerAccount), h, h, TimeProvider.System);

        var ex1 = await Assert.ThrowsAsync<ReservationGateException>(() => eligibility.Handle(new(booking.Id), Ct));
        Assert.Equal(404, ex1.StatusCode);

        var admit = CreateAdmitHandler(h, strangerUser, strangerAccount);
        var ex2 = await Assert.ThrowsAsync<ReservationGateException>(() => admit.Handle(new(booking.Id, Guid.NewGuid()), Ct));
        Assert.Equal(404, ex2.StatusCode);
    }

    [Fact]
    public async Task DeadlineExpiryTransitionsCheckingRequestToFailedDependencyWithoutMutatingBooking()
    {
        var (h, userId, accountId, booking, _) = SetupConfirmedBooking(new(2026, 12, 2, 14, 0, 0, TimeSpan.Zero));
        var admit = CreateAdmitHandler(h, userId, accountId);
        var receipt = await admit.Handle(new(booking.Id, Guid.NewGuid()), Ct);
        var stored = h.CancellationRequests.Single(x => x.Id == receipt.CancellationRequestId);

        h.ClockNow = stored.OverallDeadline.AddSeconds(1);
        var deadlineHandler = new CheckCancellationDeadlineHandler(h, h, h, h);
        var result = await deadlineHandler.Handle(new(stored.Id, stored.OverallDeadline), Ct);

        Assert.Equal(ReservationDeadlineResult.Completed, result);
        Assert.Equal("FAILED_DEPENDENCY", stored.State);
        Assert.Equal("CANCELLATION_TIMED_OUT", stored.OutcomeCode);
        Assert.Equal("CONFIRMED", booking.Status);
    }

    [Fact]
    public async Task FacilityFailureWithin15Minutes_DispatchesRefundAndDoesNotRestrict()
    {
        var start = new DateTimeOffset(2026, 12, 2, 10, 5, 0, TimeSpan.Zero); // 5m from ClockNow 10:00
        var (h, userId, accountId, booking, _) = SetupConfirmedBooking(start, deposit: 50_000m, collected: true);
        booking.RecordFacilityFailureEligibility(start.AddMinutes(-15), "UNFULFILLED_AT_DEADLINE");

        var admit = CreateAdmitHandler(h, userId, accountId);
        var signal = CreateSignalHandler(h);

        var receipt = await admit.Handle(new(booking.Id, Guid.NewGuid(), new("FACILITY_FAILURE")), Ct);
        await signal.Handle(new(receipt.CancellationRequestId, new StartCancellationAdmission(receipt.CancellationRequestId)), Ct);
        var authReq = Assert.Single(h.AccountRequests);
        await signal.Handle(new(receipt.CancellationRequestId, new AccountAccessDecisionV1(
            Guid.NewGuid(), authReq.WorkflowId, authReq.AttemptId, 1,
            userId, accountId, "driver", "CANCEL_OWN_RESERVATION", h.ClockNow, true, "ALLOWED")), Ct);
        await signal.Handle(new(receipt.CancellationRequestId, new FinalizeCancellationCommand(receipt.CancellationRequestId)), Ct);

        Assert.Equal("CANCELLED", booking.Status);
        var evidence = Assert.Single(h.CancellationEvidences);
        Assert.Equal("FACILITY_FAILURE", evidence.Reason);
        Assert.Null(evidence.RestrictedUntil);
        var disposition = Assert.Single(Dispositions(h));
        Assert.Equal(50_000m, (decimal)disposition.Amount);
        Assert.Equal("FACILITY_FAILURE_CANCELLATION", (string)disposition.Reason);
    }
}
