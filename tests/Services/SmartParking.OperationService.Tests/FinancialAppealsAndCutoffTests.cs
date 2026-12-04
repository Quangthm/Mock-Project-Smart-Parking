using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Application.Usecase.Appeals;
using SmartParking.OperationService.Application.Usecase.Fines;
using SmartParking.OperationService.Application.Usecase.ReservationGate;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Infrastructure.Messaging;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;

namespace SmartParking.OperationService.Tests;

public sealed class FinancialAppealsAndCutoffTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static ReservationDbContext CreateInMemoryDb(string? name = null)
    {
        var db = new ReservationDbContext(new DbContextOptionsBuilder<ReservationDbContext>()
            .UseInMemoryDatabase(name ?? Guid.NewGuid().ToString())
            .Options);
        return db;
    }

    [Fact]
    public async Task AC139_FacilityFailureCancellationReason_VisibleToOwnerAndDeniedToForeignDriver()
    {
        await using var db = CreateInMemoryDb();
        var ownerAccount = Guid.NewGuid();
        var foreignAccount = Guid.NewGuid();
        var reservation = ReservationRow.PrepareQuote(
            Guid.NewGuid(),
            ownerAccount,
            "51A12345",
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "PAYOS",
            Now.AddHours(2),
            Now.AddHours(4),
            Now.AddHours(4).AddMinutes(15),
            Now,
            Now.AddMinutes(10),
            100000m,
            0m,
            100000m,
            "VND",
            "{}",
            Guid.NewGuid(),
            Now.AddMinutes(15),
            "1",
            "0",
            false);
        reservation.Status = "CANCELLED";
        var evidence = ReservationCancellationEvidence.Record(
            Guid.NewGuid(),
            reservation.Id,
            ownerAccount,
            Now.AddMinutes(2),
            "FACILITY_FAILURE",
            null,
            "{}");
        await db.Reservations.AddAsync(reservation);
        await db.Set<ReservationCancellationEvidence>().AddAsync(evidence);
        await db.SaveChangesAsync();

        var repo = new ReservationRepository(db);
        var ownerHandler = new ReadOwnBookingHandler(new FakeActor(Guid.NewGuid(), ownerAccount, "driver"), repo,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ReadOwnBookingHandler>.Instance);

        var view = await ownerHandler.Handle(new ReadOwnBookingQuery(reservation.Id), CancellationToken.None);
        Assert.Equal("FACILITY_FAILURE", view.CancellationReason);
        Assert.Equal(Now.AddMinutes(2), view.CancelledAt);

        var foreignHandler = new ReadOwnBookingHandler(new FakeActor(Guid.NewGuid(), foreignAccount, "driver"), repo,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ReadOwnBookingHandler>.Instance);
        var ex = await Assert.ThrowsAsync<ReservationGateException>(() =>
            foreignHandler.Handle(new ReadOwnBookingQuery(reservation.Id), CancellationToken.None));
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task AC129_AC130_SubmitAppeal_EnforcesEligibilityOwnershipAndIdempotency()
    {
        await using var db = CreateInMemoryDb();
        var driverUser = Guid.NewGuid();
        var driverAccount = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();

        var session = new ParkingSessionRow
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SiteId = siteId,
            AccountId = driverAccount,
            OriginalPlate = "51A-123.45",
            NormalizedPlate = "51A12345",
            VehicleType = "CAR",
            EntryTime = Now.AddHours(-1),
            SessionStatus = "ACTIVE",
            CreatedAt = Now.AddHours(-1)
        };
        await db.ParkingSessions.AddAsync(session);

        var booking = ReservationRow.PrepareQuote(
            Guid.NewGuid(),
            driverAccount,
            "51A12345",
            tenantId,
            siteId,
            Guid.NewGuid(),
            "PAYOS",
            Now.AddHours(2),
            Now.AddHours(4),
            Now.AddHours(4).AddMinutes(15),
            Now,
            Now.AddMinutes(10),
            50000m,
            0m,
            50000m,
            "VND",
            "{}",
            Guid.NewGuid(),
            Now.AddMinutes(15),
            "1",
            "0",
            false);
        booking.Status = "CANCELLED";
        await db.Reservations.AddAsync(booking);
        await db.Set<ReservationCancellationEvidence>().AddAsync(
            ReservationCancellationEvidence.Record(Guid.NewGuid(), booking.Id, driverAccount, Now.AddMinutes(1), "FACILITY_FAILURE", null, "{}"));
        await db.SaveChangesAsync();

        var sessionRepo = new ParkingSessionRepository(db);
        var fineRepo = new SessionFineRepository(db);
        var appealRepo = new FinancialAppealRepository(db);
        var bookingRepo = new ReservationRepository(db);
        var uow = new TestDbUnitOfWork(db);
        var paymentClient = new FakeAppealPaymentClient();
        var notifier = new FakeAppealNotifier();

        // Issue fine via Operator handler
        var issueHandler = new IssueSessionFineCommandHandler(
            new FakeSiteAppealAuthorizer(Guid.NewGuid(), tenantId, siteId, "OPERATOR"),
            sessionRepo,
            fineRepo,
            uow,
            new StubClock(Now));
        var fine = await issueHandler.Handle(
            new IssueSessionFineCommand(siteId, session.Id, new IssueSessionFineRequest("LATE_SLOT", "Blocked aisle", 30000m)),
            CancellationToken.None);

        var submitHandler = new SubmitFinancialAppealCommandHandler(
            new FakeActor(driverUser, driverAccount, "driver"),
            fineRepo,
            sessionRepo,
            bookingRepo,
            appealRepo,
            paymentClient,
            notifier,
            uow,
            new StubClock(Now.AddMinutes(5)));

        // AC-130: Facility failure cannot be appealed
        var ffEx = await Assert.ThrowsAsync<ReservationGateException>(() => submitHandler.Handle(
            new SubmitFinancialAppealCommand(null, new SubmitFinancialAppealRequest("PAID_PARKING_FEE", booking.Id, null, "Want facility failure refund", null, 50000m)),
            CancellationToken.None));
        Assert.Equal("FACILITY_FAILURE_APPEAL_NOT_ALLOWED", ffEx.Code);

        // AC-130: Foreign Driver cannot appeal another driver's fine
        var foreignSubmit = new SubmitFinancialAppealCommandHandler(
            new FakeActor(Guid.NewGuid(), Guid.NewGuid(), "driver"),
            fineRepo, sessionRepo, bookingRepo, appealRepo, paymentClient, notifier, uow, new StubClock(Now.AddMinutes(5)));
        var authEx = await Assert.ThrowsAsync<ReservationGateException>(() => foreignSubmit.Handle(
            new SubmitFinancialAppealCommand(null, new SubmitFinancialAppealRequest("ISSUED_UNPAID_FINE", fine.FineId, fine.FineId, "Not mine", null, 30000m)),
            CancellationToken.None));
        Assert.Equal(403, authEx.StatusCode);

        // Valid submission + idempotent replay
        var key = "idem-fine-001";
        var created = await submitHandler.Handle(
            new SubmitFinancialAppealCommand(key, new SubmitFinancialAppealRequest("ISSUED_UNPAID_FINE", fine.FineId, fine.FineId, "Signage was covered during check-in", null, 30000m)),
            CancellationToken.None);
        Assert.Equal("SUBMITTED", created.Status);
        Assert.False(created.IsReplayed);

        var replayed = await submitHandler.Handle(
            new SubmitFinancialAppealCommand(key, new SubmitFinancialAppealRequest("ISSUED_UNPAID_FINE", fine.FineId, fine.FineId, "Signage was covered during check-in", null, 30000m)),
            CancellationToken.None);
        Assert.Equal(created.AppealId, replayed.AppealId);
        Assert.True(replayed.IsReplayed);

        // Duplicate active target without matching key is rejected with 409
        var dupEx = await Assert.ThrowsAsync<ReservationGateException>(() => submitHandler.Handle(
            new SubmitFinancialAppealCommand("different-key", new SubmitFinancialAppealRequest("ISSUED_UNPAID_FINE", fine.FineId, fine.FineId, "Duplicate attempt", null, 30000m)),
            CancellationToken.None));
        Assert.Equal(409, dupEx.StatusCode);
    }

    [Fact]
    public async Task AC131_AC132_AC133_AC137_CheckoutCutoff_PreVsPostCutoffAndMonthlyCoverage()
    {
        await using var db = CreateInMemoryDb();
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var driverAccount = Guid.NewGuid();
        var driverUser = Guid.NewGuid();

        var session = new ParkingSessionRow
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SiteId = siteId,
            AccountId = driverAccount,
            OriginalPlate = "51A-999.99",
            NormalizedPlate = "51A99999",
            VehicleType = "CAR",
            EntryTime = Now.AddHours(-2),
            SessionStatus = "ACTIVE",
            CreatedAt = Now.AddHours(-2)
        };
        await db.ParkingSessions.AddAsync(session);
        var fine = SessionFine.Issue(Guid.NewGuid(), tenantId, siteId, session.Id, driverAccount, "WRONG_BAY", "Parked in EV bay", 50000m, Guid.NewGuid(), Now.AddMinutes(-30));
        await db.SessionFines.AddAsync(fine);
        await db.SaveChangesAsync();

        var sessionRepo = new ParkingSessionRepository(db);
        var fineRepo = new SessionFineRepository(db);
        var prepRepo = new SessionCheckoutPreparationRepository(db);
        var appealRepo = new FinancialAppealRepository(db);
        var subsRepo = new FakeSubscribedVehicleRepository { Covered = true };
        var paymentMock = new RecordingCheckoutPaymentClient(async (_, _, _) =>
        {
            // Verify durable cutoff record ALREADY exists in DB before outbound Payment HTTP call (AC-132)!
            var prep = await prepRepo.GetLatestBySessionAsync(session.Id);
            Assert.NotNull(prep);
            Assert.True(prep.BaseFeeCovered);
            Assert.Equal(50000m, prep.FrozenFineTotal);
        });

        var uow = new TestDbUnitOfWork(db);
        var prepareHandler = new PrepareSessionCheckoutCommandHandler(
            new FakeOperatorIdentity(Guid.NewGuid(), tenantId, siteId),
            sessionRepo,
            paymentMock,
            subsRepo,
            fineRepo,
            prepRepo,
            uow,
            uow,
            new StubClock(Now),
            appealRepo);

        // AC-137: Covered session WITH issued fine STILL calls Payment with BaseFeeCovered=true & PenaltyAmount=50000
        var coveredWithFine = await prepareHandler.Handle(new PrepareSessionCheckoutCommand(siteId, session.Id, "51A99999"), CancellationToken.None);
        Assert.NotNull(coveredWithFine.Order);
        Assert.True(paymentMock.LastBaseFeeCovered);
        Assert.Equal(50000m, paymentMock.LastPenaltyAmount);

        // Now accept an appeal POST-CUTOFF while order is unpaid (AC-133)
        var appeal = FinancialAppeal.Submit(Guid.NewGuid(), "APL-TEST-1", tenantId, siteId, driverAccount,
            FinancialAppeal.TargetIssuedUnpaidFine, fine.Id, session.Id, fine.Id, session.CheckoutPaymentOrderId, null,
            null, null, "Wrong EV signage", null, 50000m, Now.AddMinutes(1));
        await db.FinancialAppeals.AddAsync(appeal);
        await db.SaveChangesAsync();

        var paymentAppealClient = new FakeAppealPaymentClient();
        var decideHandler = new DecideFinancialAppealCommandHandler(
            new FakeSiteAppealAuthorizer(Guid.NewGuid(), tenantId, siteId, "OPERATOR"),
            appealRepo,
            fineRepo,
            sessionRepo,
            prepRepo,
            uow,
            paymentAppealClient,
            new FakeAppealNotifier(),
            uow,
            new StubClock(Now.AddMinutes(2)));

        var decidedPostCutoff = await decideHandler.Handle(
            new DecideFinancialAppealCommand(siteId, appeal.Id, new DecideFinancialAppealRequest("ACCEPTED", 50000m, "Verified fault")),
            CancellationToken.None);
        Assert.Equal("ACCEPTED", decidedPostCutoff.Status);
        Assert.Equal("POST_CUTOFF_ADJUSTMENT", decidedPostCutoff.ResolutionMode);
        Assert.Equal(50000m, decidedPostCutoff.OutstandingAdjustmentAmount);
        Assert.Null(decidedPostCutoff.RefundRequestId); // No refund before settlement!

        // Simulate next preparation after unpaid order expires (AC-135) -> fine waived and covered session now owes 0
        await prepareHandler.Handle(new PrepareSessionCheckoutCommand(siteId, session.Id, "51A99999"), CancellationToken.None);
        var updatedFine = await fineRepo.GetByIdAsync(fine.Id);
        Assert.Equal(SessionFine.StatusWaived, updatedFine!.Status);
        Assert.Equal(0m, updatedFine.AdjustedAmount);
    }

    [Theory]
    [InlineData("settlement", true)]
    [InlineData("settlement", false)]
    [InlineData("prepare", true)]
    [InlineData("prepare", false)]
    [InlineData("reject", true)]
    [InlineData("reject", false)]
    [InlineData("review", true)]
    [InlineData("review", false)]
    [InlineData("escalate", true)]
    [InlineData("escalate", false)]
    [InlineData("accept", true)]
    public async Task IssuedFine_CompetingWriterReloadsAfterGuard(string other, bool decisionFirst)
    {
        using var c = new IssuedFineCase();
        if (other == "settlement")
        {
            await c.Prepare();
            c.Payment.Orders.Add(c.Evidence);
        }
        using var peer = CreateInMemoryDb(c.DatabaseName);
        var otherWork = new TestDbUnitOfWork(peer, c.SiteGate);
        // Preload stale tracked entities in both scopes, as can happen before waiting for a lock.
        await peer.FinancialAppeals.LoadAsync();
        await peer.SessionFines.LoadAsync();
        await peer.ParkingSessions.LoadAsync();
        var acquired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstWork = decisionFirst ? c.Work : otherWork;
        var secondWork = decisionFirst ? otherWork : c.Work;
        firstWork.AfterSite = () => { acquired.TrySetResult(); return release.Task; };
        secondWork.BeforeSite = () => { waiting.TrySetResult(); return Task.CompletedTask; };
        var repo = new FinancialAppealRepository(peer);
        Task Competing() => other switch
        {
            "settlement" => c.Depart(peer, otherWork),
            "prepare" => new PrepareSessionCheckoutCommandHandler(new FakeOperatorIdentity(Guid.NewGuid(),
                c.Session.TenantId, c.Session.SiteId), new ParkingSessionRepository(peer), new RecordingCheckoutPaymentClient(),
                new FakeSubscribedVehicleRepository(), new SessionFineRepository(peer), new SessionCheckoutPreparationRepository(peer),
                otherWork, otherWork, new StubClock(Now), repo).Handle(new(c.Session.SiteId, c.Session.Id, c.Session.NormalizedPlate!), default),
            "reject" => c.Decide("REJECTED", db: peer, work: otherWork),
            "review" => new StartAppealReviewCommandHandler(c.Actor, repo, c.Notifier, otherWork, otherWork, new StubClock(Now))
                .Handle(new(c.Session.SiteId, c.Appeal.Id), default),
            "escalate" => new EscalateAppealToOwnerCommandHandler(c.Actor, repo, otherWork, otherWork, new StubClock(Now))
                .Handle(new(c.Session.SiteId, c.Appeal.Id, "Owner review"), default),
            _ => c.Decide(db: peer, work: otherWork)
        };
        Task first = decisionFirst ? c.Decide() : Competing();
        var timeout = TimeSpan.FromSeconds(5);
        await acquired.Task.WaitAsync(timeout);
        Task second = decisionFirst ? Competing() : c.Decide();
        try
        {
            await waiting.Task.WaitAsync(timeout);
            Assert.False(second.IsCompleted);
        }
        finally { release.TrySetResult(); }
        await first.WaitAsync(timeout);
        if (other == "reject" || (decisionFirst && other is "review" or "escalate"))
            Assert.Equal(409, (await Assert.ThrowsAsync<ReservationGateException>(() => second.WaitAsync(timeout))).StatusCode);
        else
            await second.WaitAsync(timeout);

        c.Db.ChangeTracker.Clear();
        var current = await c.Db.FinancialAppeals.SingleAsync();
        Assert.Equal(other == "reject" && !decisionFirst ? "REJECTED" : "ACCEPTED", current.Status);
        Assert.Single(c.Db.FinancialAppealHistory.Where(h => h.Action.StartsWith("APPEAL_")));
        if (!decisionFirst && other is "review" or "escalate")
            Assert.Equal("IN_REVIEW", (await c.Db.FinancialAppealHistory.SingleAsync(h => h.Action.StartsWith("APPEAL_"))).FromStatus);
        if (other == "prepare")
            Assert.Equal(decisionFirst ? 20000m : 50000m, Assert.Single(c.Db.SessionCheckoutPreparations).FrozenFineTotal);
        if (other == "settlement")
        {
            Assert.Equal(c.CollectionId, current.PaymentCollectionId);
            Assert.Single(c.Payment.Created);
            Assert.Single(c.Db.OutboxEvents);
            Assert.Equal("REFUND_REQUESTED", current.RefundStatusSnapshot);
        }
    }

    [Fact]
    public async Task IssuedFine_ConflictingCutoffOrderCannotStrandAnAcceptedAdjustment()
    {
        using var c = new IssuedFineCase();
        c.Appeal.LinkPaymentOrder(Guid.NewGuid(), Now.AddHours(-1));
        await c.Db.SaveChangesAsync();
        await c.Prepare();
        var error = await Assert.ThrowsAsync<ReservationGateException>(() => c.Decide());
        Assert.Equal("CHECKOUT_ORDER_CONFLICT", error.Code);
        Assert.Equal("SUBMITTED", c.Appeal.Status);
        Assert.Empty(c.Notifier.PublishedIds);
        Assert.Empty(c.Db.FinancialAppealHistory);
    }

    [Fact]
    public async Task IssuedFine_SettledOrderPenaltyForAnotherFineCannotFundRefund()
    {
        using var c = new IssuedFineCase();
        var prep = SessionCheckoutPreparation.Create(Guid.NewGuid(), c.Session.TenantId, c.Session.SiteId, c.Session.Id,
            Now.AddMinutes(-2), false, 50000m, System.Text.Json.JsonSerializer.Serialize(new[]
            {
                new { fineId = Guid.NewGuid(), adjustedAmount = 50000m }
            }));
        prep.BindPaymentOrder(c.OrderId, Now);
        c.Session.AwaitCheckoutPayment(c.OrderId);
        c.Db.Add(prep);
        await c.Db.SaveChangesAsync();
        await c.Depart(c.Db, c.Work);
        c.Payment.Orders.Add(c.Evidence);
        Assert.Equal(503, (await Assert.ThrowsAsync<ReservationGateException>(() => c.Decide())).StatusCode);
        Assert.Empty(c.Payment.RefundCalls);
        Assert.Empty(c.Db.FinancialAppealHistory);
        Assert.Equal("SUBMITTED", c.Appeal.Status);
    }

    [Fact]
    public async Task IssuedFine_ConcurrentAcceptedHandoffsUseOnePaymentIdentity()
    {
        using var c = new IssuedFineCase();
        await c.Settle();
        c.Payment.Orders.Add(c.Evidence);
        using var peer = CreateInMemoryDb(c.DatabaseName);
        var work = new TestDbUnitOfWork(peer, c.SiteGate);
        c.Payment.AfterPost = async refund =>
        {
            Assert.False(c.Work.Active);
            c.Payment.AfterPost = null;
            Assert.Equal(409, (await Assert.ThrowsAsync<ReservationGateException>(
                () => c.Decide("REJECTED", db: peer, work: work))).StatusCode);
            var replay = await c.Decide(db: peer, work: work);
            Assert.True(replay.IsReplayed);
            Assert.Equal(refund.RefundRequestId, replay.RefundRequestId);
            return refund;
        };
        var decision = await c.Decide();
        Assert.False(decision.IsReplayed);
        Assert.Equal(2, c.Payment.RefundCalls.Count);
        Assert.Equal(c.Payment.RefundCalls[0], c.Payment.RefundCalls[1]);
        Assert.Single(c.Payment.Created);
        Assert.Single(c.Notifier.PublishedIds);
        Assert.Single(c.Db.FinancialAppealHistory);
    }

    [Fact]
    public async Task IssuedFine_ConcurrentLookupCannotReplaceAcceptedCollection()
    {
        using var c = new IssuedFineCase();
        await c.Settle();
        using var peer = CreateInMemoryDb(c.DatabaseName);
        var work = new TestDbUnitOfWork(peer, c.SiteGate);
        var evidence = c.Evidence;
        var winningCollection = Guid.NewGuid();
        c.Payment.BeforeLookup = async () =>
        {
            c.Payment.BeforeLookup = null;
            c.Payment.Orders.Add(evidence with { CollectionId = winningCollection });
            await c.Decide(db: peer, work: work);
            c.Payment.Orders[0] = evidence;
        };
        Assert.Equal(503, (await Assert.ThrowsAsync<ReservationGateException>(() => c.Decide())).StatusCode);
        Assert.Equal(winningCollection, (await c.Decide()).PaymentCollectionId);
        Assert.Single(c.Payment.RefundCalls);
        Assert.Single(c.Db.FinancialAppealHistory);
    }

    [Fact]
    public async Task IssuedFine_UnboundCutoffIsFrozenBeforeOrderBindingAndSettlement()
    {
        using var c = new IssuedFineCase();
        using var peer = CreateInMemoryDb(c.DatabaseName);
        var work = new TestDbUnitOfWork(peer, c.SiteGate);
        var payment = new RecordingCheckoutPaymentClient(async (_, _, _) =>
        {
            Assert.False(c.Work.Active);
            var decision = await c.Decide(db: peer, work: work);
            Assert.Null(decision.PaymentOrderId);
            Assert.Equal(30000m, decision.OutstandingAdjustmentAmount);
            Assert.Equal(50000m, Assert.Single(peer.SessionCheckoutPreparations).FrozenFineTotal);
        }) { ReplayOrderId = c.OrderId };
        await c.Prepare(payment);
        Assert.Equal(c.OrderId, (await new FinancialAppealRepository(peer).GetCurrentAsync(c.Appeal.Id))!.PaymentOrderId);
        c.Payment.Orders.Add(c.Evidence);
        await c.Depart(c.Db, c.Work);
        Assert.Equal(30000m, Assert.Single(c.Payment.RefundCalls).Amount);
        Assert.Single(c.Db.FinancialAppealHistory);
    }

    [Fact]
    public async Task IssuedFine_RejectDuringLookupPreventsPost()
    {
        using var c = new IssuedFineCase();
        await c.Settle();
        c.Payment.Orders.Add(c.Evidence);
        using var peer = CreateInMemoryDb(c.DatabaseName);
        var work = new TestDbUnitOfWork(peer, c.SiteGate);
        var lookup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        c.Payment.BeforeLookup = () => { lookup.SetResult(); return release.Task; };
        var accept = c.Decide();
        await lookup.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try { await c.Decide("REJECTED", db: peer, work: work).WaitAsync(TimeSpan.FromSeconds(5)); }
        finally { release.SetResult(); }
        Assert.Equal(409, (await Assert.ThrowsAsync<ReservationGateException>(() => accept)).StatusCode);
        Assert.Empty(c.Payment.RefundCalls);
        Assert.Single(c.Db.FinancialAppealHistory);
    }

    [Theory]
    [InlineData(30000, 20000)]
    [InlineData(50000, 0)]
    public async Task IssuedFine_PreCutoffAdjustsOnceAndCheckoutUsesRemainingFine(int amount, int remaining)
    {
        using var c = new IssuedFineCase();
        c.Work.BeforeSave = () =>
        {
            Assert.True(c.Work.HoldsSite(c.Session.SiteId));
            Assert.True(c.Work.HoldsPlate(c.Session.NormalizedPlate));
        };
        var result = await c.Decide(amount: amount);
        Assert.Equal(amount, result.PreCutoffWaivedAmount);
        Assert.True((await c.Decide(amount: amount)).IsReplayed);
        await c.Prepare();
        Assert.Equal(remaining, Assert.Single(c.Db.SessionCheckoutPreparations).FrozenFineTotal);
        Assert.Equal(remaining, c.Fine.AdjustedAmount);
        Assert.Empty(c.Payment.RefundCalls);
        Assert.Single(c.Notifier.PublishedIds);
        Assert.Single(c.Db.FinancialAppealHistory);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("tenant")]
    [InlineData("site")]
    [InlineData("session")]
    [InlineData("order")]
    [InlineData("empty")]
    [InlineData("ambiguous")]
    public async Task IssuedFine_UnverifiedSettledCollectionLeavesDecisionOpenForRetry(string fault)
    {
        using var c = new IssuedFineCase();
        await c.Settle();
        var e = c.Evidence;
        if (fault != "missing") c.Payment.Orders.Add(fault switch
        {
            "tenant" => e with { TenantId = Guid.NewGuid() },
            "site" => e with { SiteId = Guid.NewGuid() },
            "session" => e with { SessionId = Guid.NewGuid() },
            "order" => e with { OrderId = Guid.NewGuid() },
            "empty" => e with { CollectionId = Guid.Empty },
            _ => e
        });
        if (fault == "ambiguous") c.Payment.Orders.Add(e with { CollectionId = Guid.NewGuid() });
        var error = await Assert.ThrowsAsync<ReservationGateException>(() => c.Decide());
        Assert.Equal(503, error.StatusCode);
        Assert.Equal(FinancialAppeal.StatusSubmitted, c.Appeal.Status);
        Assert.Equal(0m, c.Appeal.OutstandingAdjustmentAmount);
        Assert.Empty(c.Db.FinancialAppealHistory);
        Assert.Empty(c.Notifier.PublishedIds);
        Assert.Empty(c.Payment.RefundCalls);
        c.Payment.Orders.Clear();
        c.Payment.Orders.Add(e);
        var accepted = await c.Decide();
        Assert.Equal(c.CollectionId, accepted.PaymentCollectionId);
        Assert.Equal(c.OrderId, accepted.PaymentOrderId);
        Assert.Equal("REFUND_REQUESTED", accepted.RefundStatus);
        var call = Assert.Single(c.Payment.RefundCalls);
        Assert.Equal(c.CollectionId, call.CollectionId);
        Assert.Equal($"appeal-refund:{c.Appeal.Id:N}", call.IdempotencyKey);
    }

    [Theory]
    [InlineData("lost-response")]
    [InlineData("save-failure")]
    [InlineData("wrong-amount")]
    [InlineData("wrong-order")]
    [InlineData("refusal")]
    public async Task IssuedFine_InterruptedHandoffReplaysImmutableAcceptedObligation(string fault)
    {
        using var c = new IssuedFineCase();
        await c.Settle();
        c.Payment.Orders.Add(c.Evidence);
        c.Payment.BeforePost = async request =>
        {
            Assert.False(c.Work.Active);
            using var peer = CreateInMemoryDb(c.DatabaseName);
            var committed = await peer.FinancialAppeals.SingleAsync();
            Assert.Equal("ACCEPTED", committed.Status);
            Assert.Equal(30000m, committed.OutstandingAdjustmentAmount);
            Assert.Equal(c.CollectionId, committed.PaymentCollectionId);
            Assert.Null(committed.RefundRequestId);
            Assert.Single(peer.FinancialAppealHistory);
            if (fault == "refusal")
                throw new ReservationGateException(422, "REFUND_BALANCE_EXCEEDED", "Collected balance exceeded.");
        };
        c.Payment.AfterPost = refund =>
        {
            if (fault == "lost-response") throw new ReservationGateException(503, "PAYMENT_SERVICE_UNAVAILABLE", "Reply lost.");
            if (fault == "save-failure") c.Work.BeforeSave = () => throw new IOException("Simulated outcome save failure");
            return Task.FromResult(fault switch
            {
                "wrong-amount" => refund with { Amount = refund.Amount + 1m },
                "wrong-order" => refund with { PaymentOrderId = Guid.NewGuid() },
                _ => refund
            });
        };
        if (fault == "save-failure") await Assert.ThrowsAsync<IOException>(() => c.Decide());
        else
        {
            var error = await Assert.ThrowsAsync<ReservationGateException>(() => c.Decide());
            Assert.Equal(fault == "refusal" ? 422 : 503, error.StatusCode);
            if (fault == "refusal") Assert.Equal("REFUND_BALANCE_EXCEEDED", error.Code);
        }

        c.Db.ChangeTracker.Clear();
        var outstanding = await c.Db.FinancialAppeals.SingleAsync();
        Assert.Equal(30000m, outstanding.OutstandingAdjustmentAmount);
        Assert.Null(outstanding.RefundStatusSnapshot);
        c.Payment.Orders.Clear();
        c.Payment.Lookup = _ => throw new InvalidOperationException("Replay must use the stored collection.");
        c.Payment.AfterPost = null;
        c.Payment.BeforePost = _ => { Assert.False(c.Work.Active); return Task.CompletedTask; };
        c.Work.BeforeSave = null;
        Assert.Equal(409, (await Assert.ThrowsAsync<ReservationGateException>(() => c.Decide(amount: 20000))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<ReservationGateException>(() => c.Decide("REJECTED"))).StatusCode);
        var replay = await c.Decide();
        Assert.True(replay.IsReplayed);
        Assert.Equal("REFUND_REQUESTED", replay.RefundStatus);
        Assert.Equal(0m, replay.OutstandingAdjustmentAmount);
        var created = Assert.Single(c.Payment.Created);
        Assert.Equal(created.Value.RefundRequestId, (await c.Decide()).RefundRequestId);
        Assert.All(c.Payment.RefundCalls, call =>
        {
            Assert.Equal(c.CollectionId, call.CollectionId);
            Assert.Equal(c.OrderId, call.PaymentOrderId);
            Assert.Equal(30000m, call.Amount);
            Assert.Equal(created.Key, call.IdempotencyKey);
        });
        Assert.Single(c.Db.FinancialAppealHistory);
        Assert.Single(c.Notifier.PublishedIds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IssuedFine_StatusBeforeHttpReplyValidatesAmountOrderAndIdentity(bool conflictingReply)
    {
        using var c = new IssuedFineCase();
        await c.Settle();
        c.Payment.Orders.Add(c.Evidence);
        c.Payment.AfterPost = async refund =>
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => c.Sync(refund with { Amount = 1 }, "REFUND_COMPLETED"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => c.Sync(refund with { PaymentOrderId = Guid.NewGuid() }, "REFUND_COMPLETED"));
            await c.Sync(refund, "REFUND_COMPLETED");
            await c.Sync(refund, "REFUND_COMPLETED");
            await Assert.ThrowsAsync<InvalidOperationException>(() => c.Sync(refund with { RefundRequestId = Guid.NewGuid() }, "REFUND_APPROVED"));
            return conflictingReply ? refund with { RefundRequestId = Guid.NewGuid() } : refund;
        };
        if (conflictingReply) Assert.Equal(503, (await Assert.ThrowsAsync<ReservationGateException>(() => c.Decide())).StatusCode);
        else Assert.Equal("REFUND_COMPLETED", (await c.Decide()).RefundStatus);
        Assert.Equal("REFUND_COMPLETED", (await c.Decide()).RefundStatus);
        Assert.Single(c.Payment.RefundCalls);
        Assert.Single(c.Db.FinancialAppealHistory);
        Assert.Single(c.Notifier.PublishedIds);
    }

    [Fact]
    public async Task PaidDepartureReplayResumesOnlyOutstandingRefundAndKeepsNewerRefundState()
    {
        await using var db = CreateInMemoryDb();
        var session = new ParkingSessionRow
        {
            Id = Guid.NewGuid(), TenantId = Guid.NewGuid(), SiteId = Guid.NewGuid(), AccountId = Guid.NewGuid(),
            OriginalPlate = "51A12345", NormalizedPlate = "51A12345", VehicleType = "CAR",
            EntryTime = Now.AddHours(-1), CreatedAt = Now.AddHours(-1), SessionStatus = "ACTIVE"
        };
        var order = Guid.NewGuid();
        session.AwaitCheckoutPayment(order);
        var fine = SessionFine.Issue(Guid.NewGuid(), session.TenantId, session.SiteId, session.Id,
            session.AccountId, "WRONG_BAY", "Original fine", 50000m, Guid.NewGuid(), Now.AddMinutes(-5));
        var appeal = FinancialAppeal.Submit(Guid.NewGuid(), "APL-REPLAY", session.TenantId, session.SiteId,
            session.AccountId!.Value, FinancialAppeal.TargetIssuedUnpaidFine, fine.Id, session.Id, fine.Id, order,
            null, null, null, "Wrong bay fine", null, 50000m, Now.AddMinutes(-4));
        appeal.Accept(Guid.NewGuid(), 50000m, FinancialAppeal.ResolutionPostCutoffAdjustment, "Adjustment",
            Now.AddMinutes(-3), outstandingAdjustmentAmount: 50000m);
        db.AddRange(session, fine, appeal);
        await db.SaveChangesAsync();
        var payment = new FakeAppealPaymentClient();
        var work = new TestDbUnitOfWork(db);
        var handler = new SimulatePaidGateDepartureCommandHandler(new ParkingSessionRepository(db), new ReservationRepository(db),
            new SlotAllocationRepository(db), work, work, new OccupancyOutboxStore(db),
            new SessionFineRepository(db), new FinancialAppealRepository(db), payment);
        var settlement = new SimulatePaidGateDepartureCommand(session.TenantId, session.SiteId, "PARKING_SESSION",
            session.Id, order, Now);

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(settlement, default));
        Assert.Equal(Now, session.ExitTime);
        Assert.Equal(SessionFine.StatusPaid, fine.Status);
        Assert.Single(db.OutboxEvents);
        Assert.Empty(payment.RefundCalls);

        var newFine = SessionFine.Issue(Guid.NewGuid(), session.TenantId, session.SiteId, session.Id,
            session.AccountId, "WRONG_BAY", "Later fine", 1000m, Guid.NewGuid(), Now.AddMinutes(1));
        db.Add(newFine);
        await db.SaveChangesAsync();
        payment.Orders.Add(new(order, session.TenantId, session.SiteId, session.Id, Guid.NewGuid(),
            0, 50000m, 50000m, 50000m, "VND", Now, "PAID"));
        await handler.Handle(settlement with { OccurredAt = Now.AddSeconds(1) }, default);
        Assert.Empty(payment.RefundCalls);
        await handler.Handle(settlement, default);
        var call = Assert.Single(payment.RefundCalls);
        Assert.Equal($"appeal-refund:{appeal.Id:N}", call.IdempotencyKey);
        Assert.Equal("REFUND_REQUESTED", appeal.RefundStatusSnapshot);
        var refundId = appeal.RefundRequestId!.Value;
        appeal.AttachRefundOutcome(refundId, "REFUND_COMPLETED", Now.AddMinutes(2));
        appeal.AttachRefundOutcome(refundId, "REFUND_REQUESTED", Now);
        await db.SaveChangesAsync();

        await handler.Handle(settlement, default);
        Assert.Single(payment.RefundCalls);
        Assert.Single(db.OutboxEvents);
        Assert.Equal(SessionFine.StatusIssued, newFine.Status);
        Assert.Equal("REFUND_COMPLETED", appeal.RefundStatusSnapshot);
    }

    [Fact]
    public async Task CheckoutPrepareReplayReusesOriginalBindingAndCapturesNewEvidence()
    {
        await using var db = CreateInMemoryDb();
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var session = new ParkingSessionRow
        {
            Id = Guid.NewGuid(), TenantId = tenantId, SiteId = siteId,
            ReservationId = Guid.NewGuid(),
            OriginalPlate = "51A99999", NormalizedPlate = "51A99999", VehicleType = "CAR",
            EntryTime = now.AddHours(-1), SessionStatus = "ACTIVE", CreatedAt = now.AddHours(-1)
        };
        db.ParkingSessions.Add(session);
        await db.SaveChangesAsync();

        var payment = new RecordingCheckoutPaymentClient { ReplayOrderId = Guid.NewGuid() };
        var prepRepo = new SessionCheckoutPreparationRepository(db);
        var pricing = new CalculateCheckoutPricingQueryHandler(
            new FakeOperatorIdentity(Guid.NewGuid(), tenantId, siteId), new ParkingSessionRepository(db), payment);
        await pricing.Handle(new CalculateCheckoutPricingQuery(siteId, session.ReservationId!.Value, "RESERVATION",
            "MOTORCYCLE", now, now), default);
        Assert.Equal((session.Id, "PARKING_SESSION", "CAR", session.EntryTime), payment.LastPricingRequest);
        Assert.Equal("ACTIVE", session.SessionStatus);
        Assert.Empty(db.SessionCheckoutPreparations);
        var work = new TestDbUnitOfWork(db);
        PrepareReservationCheckoutCommandHandler Handler(DateTimeOffset time) => new(
            new FakeOperatorIdentity(Guid.NewGuid(), tenantId, siteId), payment, new FakeSubscribedVehicleRepository(),
            new ParkingSessionRepository(db), new SessionFineRepository(db), prepRepo,
            work, work, new StubClock(time));

        var reservationId = session.ReservationId.Value;
        var first = await Handler(now).Handle(new PrepareReservationCheckoutCommand(siteId, reservationId, "51A99999", ImageData: "first"), default);
        var firstPrep = await prepRepo.GetByOrderIdAsync(first.Order!.OrderId);
        Assert.NotNull(firstPrep);

        var retry = await Handler(now.AddSeconds(2)).Handle(new PrepareReservationCheckoutCommand(siteId, reservationId, "51A99999", ImageData: "retry"), default);
        Assert.Equal(first.Order.OrderId, retry.Order!.OrderId);
        var bindings = await db.SessionCheckoutPreparations.Where(prep => prep.PaymentOrderId == retry.Order.OrderId).ToListAsync();
        Assert.Equal(firstPrep.Id, Assert.Single(bindings).Id);
        Assert.Equal("retry", session.ExitImageUrl);
        Assert.Equal("PENDING_PAYMENT", session.SessionStatus);

        payment.ReplayOrderId = Guid.NewGuid();
        var replacement = await Handler(now.AddMinutes(16)).Handle(new PrepareReservationCheckoutCommand(siteId, reservationId, "51A99999"), default);
        Assert.Equal(replacement.Order!.OrderId, session.CheckoutPaymentOrderId);
        Assert.NotNull(await prepRepo.GetByOrderIdAsync(replacement.Order.OrderId));
    }

    [Fact]
    public void SubmitFinancialAppealValidator_EnforcesReasonLength10AndHttpScheme()
    {
        var validator = new SubmitFinancialAppealCommandValidator();

        var shortReason = validator.Validate(new SubmitFinancialAppealCommand(
            null,
            new SubmitFinancialAppealRequest("ISSUED_UNPAID_FINE", Guid.NewGuid(), null, "Too short", "https://example.com/e.jpg", 10000m)));
        Assert.False(shortReason.IsValid);

        var badScheme = validator.Validate(new SubmitFinancialAppealCommand(
            null,
            new SubmitFinancialAppealRequest("ISSUED_UNPAID_FINE", Guid.NewGuid(), null, "Detailed reason longer than ten chars", "javascript:alert(1)", 10000m)));
        Assert.False(badScheme.IsValid);

        var valid = validator.Validate(new SubmitFinancialAppealCommand(
            null,
            new SubmitFinancialAppealRequest("ISSUED_UNPAID_FINE", Guid.NewGuid(), null, "Detailed reason longer than ten chars", "https://cdn.smartpark.vn/ev.png", 10000m)));
        Assert.True(valid.IsValid);
    }

    [Fact]
    public async Task AppealPaymentHttpAdapter_ParsesValidEnvelope_AndRejectsIncompleteOrMalformedJson()
    {
        var orderId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("eligible-settled-orders", StringComparison.Ordinal))
            {
                var body = System.Text.Json.JsonSerializer.Serialize(new
                {
                    success = true,
                    data = new[]
                    {
                        new
                        {
                            orderId,
                            tenantId,
                            siteId = Guid.NewGuid(),
                            sessionId = Guid.NewGuid(),
                            collectionId = Guid.NewGuid(),
                            baseParkingFee = 20000m,
                            penaltyFee = 5000m,
                            paidAmount = 25000m,
                            remainingRefundableAmount = 25000m,
                            currency = "VND",
                            paidAt = DateTimeOffset.UtcNow,
                            orderStatus = "PAID"
                        }
                    }
                });
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
                });
            }

            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("{not-json", System.Text.Encoding.UTF8, "application/json")
            });
        });

        var client = new System.Net.Http.HttpClient(handler) { BaseAddress = new Uri("https://payment.test") };
        var cfg = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
        var adapter = new SmartParking.OperationService.Infrastructure.Clients.AppealPaymentHttpAdapter(client, cfg);

        var orders = await adapter.ListEligibleSettledOrdersAsync(Guid.NewGuid());
        var row = Assert.Single(orders);
        Assert.Equal(orderId, row.OrderId);
        Assert.Equal(25000m, row.PaidAmount);

        var ex = await Assert.ThrowsAsync<ReservationGateException>(() =>
            adapter.RequestAppealRefundAsync(new AppealRefundCreationRequest(
                Guid.NewGuid(), tenantId, Guid.NewGuid(), Guid.NewGuid(), orderId, Guid.NewGuid(), 5000m, "PAID_CHECKOUT_FINE", "Valid reason", null, "k1")));
        Assert.Equal(503, ex.StatusCode);
    }

    private sealed class IssuedFineCase : IDisposable
    {
        public readonly string DatabaseName = Guid.NewGuid().ToString();
        public readonly SemaphoreSlim SiteGate = new(1);
        public readonly ReservationDbContext Db;
        public readonly TestDbUnitOfWork Work;
        public readonly FakeAppealPaymentClient Payment = new();
        public readonly FakeAppealNotifier Notifier = new();
        public readonly FakeSiteAppealAuthorizer Actor;
        public readonly ParkingSessionRow Session;
        public readonly SessionFine Fine;
        public readonly FinancialAppeal Appeal;
        public readonly Guid OrderId = Guid.NewGuid();
        public readonly Guid CollectionId = Guid.NewGuid();

        public IssuedFineCase()
        {
            Db = CreateInMemoryDb(DatabaseName);
            Work = new(Db, SiteGate);
            Session = new()
            {
                Id = Guid.NewGuid(), TenantId = Guid.NewGuid(), SiteId = Guid.NewGuid(), AccountId = Guid.NewGuid(),
                NormalizedPlate = "51A12345", OriginalPlate = "51A12345", VehicleType = "CAR",
                SessionStatus = "ACTIVE", EntryTime = Now.AddHours(-2), CreatedAt = Now.AddHours(-2)
            };
            Fine = SessionFine.Issue(Guid.NewGuid(), Session.TenantId, Session.SiteId, Session.Id,
                Session.AccountId, "WRONG_BAY", "Test fine", 50000m, Guid.NewGuid(), Now.AddHours(-1));
            Appeal = FinancialAppeal.Submit(Guid.NewGuid(), "APL-TEST", Session.TenantId, Session.SiteId,
                Session.AccountId!.Value, FinancialAppeal.TargetIssuedUnpaidFine, Fine.Id, Session.Id, Fine.Id,
                null, null, null, null, "Wrong bay fine", null, 30000m, Now.AddMinutes(-30));
            Actor = new(Guid.NewGuid(), Session.TenantId, Session.SiteId, "OPERATOR");
            Db.AddRange(Session, Fine, Appeal);
            Db.SaveChanges();
            Payment.Lookup = account => { Assert.False(Work.Active); Assert.Equal(Session.AccountId, account); };
            Payment.BeforePost = _ => { Assert.False(Work.Active); return Task.CompletedTask; };
        }

        public SettledOrderForAppeal Evidence => new(OrderId, Session.TenantId, Session.SiteId, Session.Id,
            CollectionId, 10000m, 50000m, 60000m, 60000m, "VND", Now, "PAID");

        public Task<FinancialAppealDto> Decide(string decision = "ACCEPTED", decimal amount = 30000m,
            ReservationDbContext? db = null, TestDbUnitOfWork? work = null)
        {
            db ??= Db;
            work ??= Work;
            return new DecideFinancialAppealCommandHandler(Actor, new FinancialAppealRepository(db),
                new SessionFineRepository(db), new ParkingSessionRepository(db), new SessionCheckoutPreparationRepository(db),
                work, Payment, Notifier, work, new StubClock(Now)).Handle(new(Session.SiteId, Appeal.Id,
                    new(decision, amount, "Confirmed fine correction")), default);
        }

        public async Task Prepare(RecordingCheckoutPaymentClient? payment = null)
        {
            payment ??= new RecordingCheckoutPaymentClient { ReplayOrderId = OrderId };
            await new PrepareSessionCheckoutCommandHandler(new FakeOperatorIdentity(Guid.NewGuid(), Session.TenantId, Session.SiteId),
                new ParkingSessionRepository(Db), payment, new FakeSubscribedVehicleRepository(), new SessionFineRepository(Db),
                new SessionCheckoutPreparationRepository(Db), Work, Work, new StubClock(Now.AddMinutes(-2)),
                new FinancialAppealRepository(Db)).Handle(new(Session.SiteId, Session.Id, Session.NormalizedPlate!), default);
        }

        public Task Depart(ReservationDbContext db, TestDbUnitOfWork work) =>
            new SimulatePaidGateDepartureCommandHandler(new ParkingSessionRepository(db), new ReservationRepository(db),
                new SlotAllocationRepository(db), work, work, new OccupancyOutboxStore(db), new SessionFineRepository(db),
                new FinancialAppealRepository(db), Payment).Handle(new(Session.TenantId, Session.SiteId,
                    "PARKING_SESSION", Session.Id, OrderId, Now), default);

        public async Task Settle()
        {
            await Prepare();
            await Depart(Db, Work);
        }

        public async Task Sync(AppealRefundCreationResult refund, string status)
        {
            using var db = CreateInMemoryDb(DatabaseName);
            var work = new TestDbUnitOfWork(db, SiteGate);
            var message = new RefundStatusChangedV1(refund.RefundRequestId, Session.TenantId, refund.PaymentOrderId,
                "FINANCIAL_APPEAL", Appeal.Id, status, refund.Amount, Session.AccountId, Now.AddMinutes(1));
            var context = System.Reflection.DispatchProxy.Create<MassTransit.ConsumeContext<RefundStatusChangedV1>, CheckoutRealtimeTests.PortStub>();
            ((CheckoutRealtimeTests.PortStub)(object)context).Call = name => name switch
            {
                "get_Message" => message,
                "get_CancellationToken" => CancellationToken.None,
                _ => null
            };
            await new AppealRefundStatusSyncedConsumer(new FinancialAppealRepository(db), work, work).Consume(context);
        }

        public void Dispose()
        {
            Db.Dispose();
            SiteGate.Dispose();
        }
    }

    private sealed class StubClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeActor(Guid userId, Guid accountId, string role) : ICurrentActor
    {
        public Guid? UserId => userId;
        public Guid? AccountId => accountId;
        public string? Role => role;
    }

    private sealed class FakeOperatorIdentity(Guid userId, Guid tenantId, Guid siteId) : IOperatorIdentityClient
    {
        public Task<OperatorSiteScope> RequireSiteAsync(Guid requestedSiteId, CancellationToken ct) =>
            Task.FromResult(new OperatorSiteScope(userId, tenantId, requestedSiteId == siteId ? siteId : requestedSiteId));

        public Task<OperatorSiteScope> AuthorizeSiteAsync(Guid requestedSiteId, string bearerToken, CancellationToken ct) =>
            RequireSiteAsync(requestedSiteId, ct);
    }

    private sealed class FakeSiteAppealAuthorizer(Guid userId, Guid tenantId, Guid siteId, string role) : ISiteAppealAuthorizer
    {
        public async Task<IReadOnlyList<AppealSiteActor>> ListAppealReviewerScopesAsync(Guid requestedSiteId, CancellationToken ct = default) =>
            [await RequireSiteAppealReviewerAsync(requestedSiteId, Guid.Empty, ct)];

        public Task<AppealSiteActor> RequireSessionFineReaderAsync(Guid requestedSiteId, Guid sessionId, CancellationToken ct = default) =>
            RequireSiteOperatorOrOwnerAsync(requestedSiteId, ct);

        public Task<AppealSiteActor> RequireSiteAppealReviewerAsync(Guid requestedSiteId, Guid appealId, CancellationToken ct = default) =>
            Task.FromResult(new AppealSiteActor(userId, tenantId, siteId, role));

        public Task<AppealSiteActor> RequireSiteOperatorOrOwnerAsync(Guid requestedSiteId, CancellationToken ct = default) =>
            Task.FromResult(new AppealSiteActor(userId, tenantId, siteId, role));
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }

    private sealed class TestDbUnitOfWork(ReservationDbContext db, SemaphoreSlim? sharedSite = null)
        : IUnitOfWork, IOperationsConcurrency
    {
        private readonly SemaphoreSlim gate = sharedSite ?? new(1);
        public bool Active { get; private set; }
        private Guid? site;
        private string? plate;
        public Func<Task>? BeforeSite { get; set; }
        public Func<Task>? AfterSite { get; set; }
        public Action? BeforeSave { get; set; }
        public IReservationRepository Reservations => null!;
        public IParkingSessionRepository ParkingSessions => null!;
        public ISlotAllocationRepository SlotAllocations => null!;
        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            Assert.False(Active);
            Active = true;
            return Task.FromResult<IUnitOfWorkTransaction>(new Transaction(this));
        }

        public bool HoldsSite(Guid siteId) => Active && site == siteId;
        public bool HoldsPlate(string? normalizedPlate) => Active && plate == normalizedPlate;
        public Task LockVehicleAsync(string normalizedPlate, CancellationToken ct)
        {
            Assert.True(Active);
            Assert.Null(site);
            Assert.False(string.IsNullOrWhiteSpace(normalizedPlate));
            plate = normalizedPlate;
            return Task.CompletedTask;
        }

        public async Task LockSiteAsync(Guid siteId, CancellationToken ct)
        {
            Assert.True(Active);
            if (site == siteId) return;
            if (BeforeSite is not null) await BeforeSite();
            await gate.WaitAsync(ct);
            site = siteId;
            if (AfterSite is not null) await AfterSite();
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            BeforeSave?.Invoke();
            return db.SaveChangesAsync(cancellationToken);
        }

        private sealed class Transaction(TestDbUnitOfWork owner) : IUnitOfWorkTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken = default)
            {
                Assert.True(owner.Active);
                Assert.NotNull(owner.site);
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                owner.Active = false;
                owner.plate = null;
                if (owner.site.HasValue) owner.gate.Release();
                owner.site = null;
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class FakeSubscribedVehicleRepository : ISubscribedVehicleRepository
    {
        public bool Covered { get; set; }
        public Task<bool> IsCoveredAsync(Guid tenantId, Guid siteId, string normalizedPlate, DateTimeOffset at, CancellationToken ct) =>
            Task.FromResult(Covered);
    }

    private sealed class FakeAppealNotifier : IAppealNotificationPublisher
    {
        public List<Guid> PublishedIds { get; } = [];
        public Task PublishStatusChangedAsync(Guid appealId, string appealNumber, Guid tenantId, Guid siteId, Guid driverAccountId,
            string status, string? resolutionMode, decimal? approvedAmount, Guid? refundRequestId, string? refundStatus,
            string? decisionNote, DateTimeOffset occurredAt, CancellationToken ct = default)
        {
            PublishedIds.Add(appealId);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAppealPaymentClient : IAppealPaymentClient
    {
        public List<SettledOrderForAppeal> Orders { get; } = [];
        public List<AppealRefundCreationRequest> RefundCalls { get; } = [];
        public Dictionary<string, AppealRefundCreationResult> Created { get; } = [];
        public Func<Task>? BeforeLookup { get; set; }
        public Action<Guid>? Lookup { get; set; }
        public Func<AppealRefundCreationRequest, Task>? BeforePost { get; set; }
        public Func<AppealRefundCreationResult, Task<AppealRefundCreationResult>>? AfterPost { get; set; }

        public async Task<IReadOnlyList<SettledOrderForAppeal>> ListEligibleSettledOrdersAsync(Guid driverAccountId, CancellationToken ct = default)
        {
            Lookup?.Invoke(driverAccountId);
            if (BeforeLookup is not null) await BeforeLookup();
            return Orders;
        }

        public async Task<AppealRefundCreationResult> RequestAppealRefundAsync(AppealRefundCreationRequest request, CancellationToken ct = default)
        {
            if (BeforePost is not null) await BeforePost(request);
            RefundCalls.Add(request);
            if (!Created.TryGetValue(request.IdempotencyKey, out var result))
            {
                result = new(Guid.NewGuid(), request.PaymentOrderId, "REFUND_REQUESTED", request.Amount, Now);
                Created.Add(request.IdempotencyKey, result);
            }
            return AfterPost is null ? result : await AfterPost(result);
        }
    }

    private sealed class RecordingCheckoutPaymentClient(Func<Guid, decimal, bool, Task>? onBeforeReturn = null) : ICheckoutPaymentClient
    {
        public Guid? ReplayOrderId { get; set; }
        public (Guid ReferenceId, string ReferenceType, string VehicleType, DateTimeOffset EntryTime) LastPricingRequest { get; private set; }
        public decimal LastPenaltyAmount { get; private set; }
        public bool LastBaseFeeCovered { get; private set; }

        public Task<CheckoutPricing> CalculateAsync(Guid tenantId, Guid siteId, Guid referenceId, string referenceType,
            string vehicleType, DateTimeOffset entryTime, DateTimeOffset pricingCutoffAt, CancellationToken ct)
        {
            LastPricingRequest = (referenceId, referenceType, vehicleType, entryTime);
            return Task.FromResult(new CheckoutPricing(20000, "VND", 60, false));
        }

        public async Task<CheckoutPaymentPreparation> PrepareAsync(Guid tenantId, Guid siteId, Guid sessionId, Guid? reservationId,
            string vehicleType, DateTimeOffset entryTime, DateTimeOffset pricingCutoffAt, string plateNumber, Guid? accountId,
            CancellationToken ct, decimal? developmentTestAmount = null, decimal penaltyAmount = 0, string? penaltyReason = null,
            bool baseFeeCovered = false, string? fineAttributionJson = null)
        {
            LastPenaltyAmount = penaltyAmount;
            LastBaseFeeCovered = baseFeeCovered;
            if (onBeforeReturn is not null)
                await onBeforeReturn(sessionId, penaltyAmount, baseFeeCovered);

            var orderId = ReplayOrderId ?? Guid.NewGuid();
            var total = (baseFeeCovered ? 0m : 20000m) + penaltyAmount;
            return new CheckoutPaymentPreparation(
                new CheckoutPricing((long)total, "VND", 60, total == 0),
                new CheckoutPaymentOrder(orderId, "ORD-TEST-1", total, "PENDING", pricingCutoffAt.AddMinutes(15)),
                IsMonthlyCovered: false);
        }

        public Task<CheckoutPaymentCheckout> InitiateAsync(Guid orderId, string idempotencyKey, CancellationToken ct,
            string? returnUrl = null, string? cancelUrl = null) => throw new NotSupportedException();
        public Task<CheckoutPaymentStatus> ConfirmCashAsync(Guid orderId, string idempotencyKey, CancellationToken ct) => throw new NotSupportedException();
        public Task<CheckoutPaymentStatus> DemoPayAsync(Guid orderId, CancellationToken ct) => throw new NotSupportedException();
        public Task<CheckoutPaymentStatus> GetStatusAsync(Guid transactionId, CancellationToken ct) => throw new NotSupportedException();
    }
}
