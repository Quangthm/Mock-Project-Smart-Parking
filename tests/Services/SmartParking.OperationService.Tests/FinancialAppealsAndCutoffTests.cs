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
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;

namespace SmartParking.OperationService.Tests;

public sealed class FinancialAppealsAndCutoffTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static ReservationDbContext CreateInMemoryDb()
    {
        var db = new ReservationDbContext(new DbContextOptionsBuilder<ReservationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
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
            new FakeConcurrency(),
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
            new FakeConcurrency(),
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
        var handler = new SimulatePaidGateDepartureCommandHandler(new ParkingSessionRepository(db), new ReservationRepository(db),
            new SlotAllocationRepository(db), new FakeConcurrency(), new TestDbUnitOfWork(db), new OccupancyOutboxStore(db),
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
        PrepareReservationCheckoutCommandHandler Handler(DateTimeOffset time) => new(
            new FakeOperatorIdentity(Guid.NewGuid(), tenantId, siteId), payment, new FakeSubscribedVehicleRepository(),
            new ParkingSessionRepository(db), new SessionFineRepository(db), prepRepo,
            new FakeConcurrency(), new TestDbUnitOfWork(db), new StubClock(time));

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
        public Task<AppealSiteActor> RequireSiteAppealReviewerAsync(Guid requestedSiteId, CancellationToken ct = default) =>
            Task.FromResult(new AppealSiteActor(userId, tenantId, siteId, role));

        public Task<AppealSiteActor> RequireSiteOperatorOrOwnerAsync(Guid requestedSiteId, CancellationToken ct = default) =>
            Task.FromResult(new AppealSiteActor(userId, tenantId, siteId, role));
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }

    private sealed class FakeConcurrency : IOperationsConcurrency
    {
        public bool HoldsSite(Guid siteId) => true;
        public bool HoldsPlate(string? normalizedPlate) => true;
        public Task LockSiteAsync(Guid siteId, CancellationToken ct) => Task.CompletedTask;
        public Task LockVehicleAsync(string normalizedPlate, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class TestDbUnitOfWork(ReservationDbContext db) : IUnitOfWork
    {
        public IReservationRepository Reservations => null!;
        public IParkingSessionRepository ParkingSessions => null!;
        public ISlotAllocationRepository SlotAllocations => null!;
        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IUnitOfWorkTransaction>(new NoOpTransaction());
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            db.SaveChangesAsync(cancellationToken);

        private sealed class NoOpTransaction : IUnitOfWorkTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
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

        public Task<IReadOnlyList<SettledOrderForAppeal>> ListEligibleSettledOrdersAsync(Guid driverAccountId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SettledOrderForAppeal>>(Orders);

        public Task<AppealRefundCreationResult> RequestAppealRefundAsync(AppealRefundCreationRequest request, CancellationToken ct = default)
        {
            RefundCalls.Add(request);
            return Task.FromResult(new AppealRefundCreationResult(Guid.NewGuid(), request.PaymentOrderId, "REFUND_REQUESTED", request.Amount, DateTimeOffset.UtcNow));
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
