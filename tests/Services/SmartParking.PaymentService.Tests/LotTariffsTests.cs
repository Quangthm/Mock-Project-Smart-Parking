using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SmartParking.PaymentService.API.Common;
using SmartParking.PaymentService.Application;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.DTOs.PassPlans;
using SmartParking.PaymentService.Application.DTOs.Tariffs;
using SmartParking.PaymentService.Application.Usecase.Tariffs;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Exceptions;
using SmartParking.PaymentService.Domain.Pricing;
using SmartParking.PaymentService.Persistence;
using SmartParking.PaymentService.Persistence.Adapters;
using SmartParking.PaymentService.Persistence.Repositories;

namespace SmartParking.PaymentService.Tests;

public sealed class LotTariffsTests
{
    private static readonly Guid OwnerUserId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid TenantId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid SiteId = Guid.Parse("33333333-3333-4333-8333-333333333333");

    private static PaymentDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseInMemoryDatabase($"payment-lot-tariffs-{Guid.NewGuid():N}")
            .Options;
        return new PaymentDbContext(options);
    }

    private static UpsertSiteTariffRequest BuildTwoBlockRequest(
        long dayRate,
        long nightRate,
        DateTimeOffset? effectiveFrom = null,
        int? graceMinutes = 15,
        string? name = "Demo Car Tariff") =>
        new(
            Name: name,
            FreeParkingGraceMinutes: graceMinutes,
            TimeZoneId: "Asia/Ho_Chi_Minh",
            RoundingMode: "HALF_UP_THOUSAND",
            EffectiveFrom: effectiveFrom,
            TimeBlocks:
            [
                new TariffTimeBlockDto("DAY_SHIFT", "06:00", "18:00", dayRate),
                new TariffTimeBlockDto("NIGHT_SHIFT", "18:00", "06:00", nightRate)
            ]);

    [Fact]
    public async Task DiscoveryReadsTheRevisionWrittenByTheOwnerWorkflow()
    {
        await using var db = CreateDbContext();
        var clock = new MutableClock(DateTimeOffset.Parse("2026-12-02T04:00:00Z"));
        var owner = new UpsertSiteTariffCommandHandler(new StubOwnerSiteAccessPort(OwnerUserId, TenantId, SiteId),
            new SiteTariffRepository(db), clock);
        var reader = new DiscoveryPriceHandler(new DiscoveryPriceSource(db), clock, new ParkingPricingCalculator());
        var query = new DiscoveryPriceQuery([new(SiteId, TenantId)], "CAR", clock.GetUtcNow());
        Assert.Equal("not_configured", Assert.Single((await reader.Handle(query, default)).Items).Reason);
        await owner.Handle(new(SiteId, "CAR", BuildTwoBlockRequest(20_000, 30_000)), default);
        var hourly = await reader.Handle(query, default);
        var interval = await reader.Handle(query with { StartAt = query.At, EndAt = query.At.AddMinutes(30) }, default);
        Assert.Equal(20_000, Assert.Single(hourly.Items).Price!.AmountVnd);
        Assert.Equal(10_000, Assert.Single(interval.Items).Price!.AmountVnd);
    }

    [Fact]
    public async Task Upsert_ImmediateAndUpdate_PersistsImmutableRevisions_AndAppliesToCalculatorImmediately()
    {
        await using var db = CreateDbContext();
        var clock = new MutableClock(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero));
        var repo = new SiteTariffRepository(db);
        var siteAccess = new StubOwnerSiteAccessPort(OwnerUserId, TenantId, SiteId);

        var upsertHandler = new UpsertSiteTariffCommandHandler(siteAccess, repo, clock);
        var getHandler = new GetSiteTariffsQueryHandler(siteAccess, repo, clock);
        var revisionsHandler = new GetSiteTariffRevisionsQueryHandler(siteAccess, repo);
        var adapter = new TariffPersistenceAdapter(db, NullLogger<TariffPersistenceAdapter>.Instance, clock);
        var calculator = new ParkingPricingCalculator();

        // 1. Create initial revision
        var created = await upsertHandler.Handle(
            new UpsertSiteTariffCommand(SiteId, "CAR", BuildTwoBlockRequest(20_000, 30_000)),
            CancellationToken.None);

        Assert.False(created.IsScheduled);
        Assert.Equal("CAR", created.VehicleType);
        Assert.Equal(1, created.Revision.RevisionNumber);
        Assert.Equal(20_000, created.Revision.TimeBlocks[0].RatePerHourVnd);

        // 2. Advance clock and publish immediate update (30k day / 45k night)
        clock.Advance(TimeSpan.FromHours(1));
        var updated = await upsertHandler.Handle(
            new UpsertSiteTariffCommand(SiteId, "car", BuildTwoBlockRequest(30_000, 45_000, graceMinutes: 10)),
            CancellationToken.None);

        Assert.False(updated.IsScheduled);
        Assert.Equal(created.TariffId, updated.TariffId);
        Assert.Equal(2, updated.Revision.RevisionNumber);
        Assert.Equal(10, updated.Revision.FreeParkingGraceMinutes);

        // 3. Verify active tariff via GET and TariffPersistenceAdapter
        var fetched = await getHandler.Handle(new GetSiteTariffsQuery(SiteId, "CAR", null), CancellationToken.None);
        Assert.Single(fetched.Tariffs);
        Assert.NotNull(fetched.Tariffs[0].ActiveRevision);
        Assert.Equal(2, fetched.Tariffs[0].ActiveRevision!.RevisionNumber);
        Assert.Empty(fetched.Tariffs[0].ScheduledRevisions);

        var activePolicy = await adapter.GetActivePolicyAsync(TenantId, SiteId, PricingVehicleType.CAR);
        Assert.NotNull(activePolicy);
        Assert.Equal(2, activePolicy!.PolicyVersion);
        Assert.Equal(10, activePolicy.FreeParkingGraceMinutes);

        // 4. Verify live pricing calculation uses the newly saved 30,000 VND/hr rate
        var calcResult = calculator.Calculate(new PricingCalculationRequest(
            TenantId: TenantId,
            SiteId: SiteId,
            VehicleType: PricingVehicleType.CAR,
            EntryTime: new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.FromHours(7)),
            ExitTime: new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.FromHours(7)),
            Policy: activePolicy));
        Assert.Equal(60_000L, calcResult.FinalAmountVnd);

        // 5. Verify immutable revision history (rev 1 closed, rev 2 open)
        var history = await revisionsHandler.Handle(new GetSiteTariffRevisionsQuery(SiteId, "CAR"), CancellationToken.None);
        Assert.Equal(2, history.Count);
        Assert.Equal(2, history[0].RevisionNumber);
        Assert.Null(history[0].EffectiveTo);
        Assert.Equal(1, history[1].RevisionNumber);
        Assert.Equal(history[0].EffectiveFrom, history[1].EffectiveTo);
        Assert.Equal(20_000, history[1].TimeBlocks[0].RatePerHourVnd);
    }

    [Fact]
    public async Task Upsert_ScheduledFutureEffectiveFrom_DoesNotLeakEarly_AndActivatesOnSchedule()
    {
        await using var db = CreateDbContext();
        var t0 = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        var clock = new MutableClock(t0);
        var repo = new SiteTariffRepository(db);
        var siteAccess = new StubOwnerSiteAccessPort(OwnerUserId, TenantId, SiteId);

        var upsertHandler = new UpsertSiteTariffCommandHandler(siteAccess, repo, clock);
        var getHandler = new GetSiteTariffsQueryHandler(siteAccess, repo, clock);
        var adapter = new TariffPersistenceAdapter(db, NullLogger<TariffPersistenceAdapter>.Instance, clock);

        // Active rev 1: 20,000 / 30,000
        await upsertHandler.Handle(
            new UpsertSiteTariffCommand(SiteId, "CAR", BuildTwoBlockRequest(20_000, 30_000)),
            CancellationToken.None);

        // Schedule rev 2 for t0 + 2 days: 50,000 / 70,000
        var scheduledAt = t0.AddDays(2);
        var scheduled = await upsertHandler.Handle(
            new UpsertSiteTariffCommand(SiteId, "CAR", BuildTwoBlockRequest(50_000, 70_000, effectiveFrom: scheduledAt, graceMinutes: 20)),
            CancellationToken.None);

        Assert.True(scheduled.IsScheduled);
        Assert.Equal(2, scheduled.Revision.RevisionNumber);
        Assert.Equal(scheduledAt, scheduled.Revision.EffectiveFrom);

        // Before scheduledAt: rev 1 must still be active!
        var beforeGet = await getHandler.Handle(new GetSiteTariffsQuery(SiteId, "CAR", null), CancellationToken.None);
        Assert.Equal(1, beforeGet.Tariffs[0].ActiveRevision!.RevisionNumber);
        Assert.Single(beforeGet.Tariffs[0].ScheduledRevisions);
        Assert.Equal(2, beforeGet.Tariffs[0].ScheduledRevisions[0].RevisionNumber);

        var policyBefore = await adapter.GetActivePolicyAsync(TenantId, SiteId, PricingVehicleType.CAR);
        Assert.NotNull(policyBefore);
        Assert.Equal(1, policyBefore!.PolicyVersion);
        Assert.Equal(20_000L, policyBefore.TimeBlocks[0].RatePerHourVnd);
        Assert.Equal(15, policyBefore.FreeParkingGraceMinutes);

        // Advance clock to scheduledAt: rev 2 must activate automatically!
        clock.Set(scheduledAt);
        var policyAfter = await adapter.GetActivePolicyAsync(TenantId, SiteId, PricingVehicleType.CAR);
        Assert.NotNull(policyAfter);
        Assert.Equal(2, policyAfter!.PolicyVersion);
        Assert.Equal(50_000L, policyAfter.TimeBlocks[0].RatePerHourVnd);
        Assert.Equal(20, policyAfter.FreeParkingGraceMinutes);
    }

    [Fact]
    public async Task Upsert_DuplicateScheduledEffectiveFrom_ThrowsConflict_MappedTo409()
    {
        await using var db = CreateDbContext();
        var t0 = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        var clock = new MutableClock(t0);
        var repo = new SiteTariffRepository(db);
        var siteAccess = new StubOwnerSiteAccessPort(OwnerUserId, TenantId, SiteId);
        var upsertHandler = new UpsertSiteTariffCommandHandler(siteAccess, repo, clock);

        var scheduledAt = t0.AddDays(1);
        await upsertHandler.Handle(
            new UpsertSiteTariffCommand(SiteId, "MOTORCYCLE", BuildTwoBlockRequest(10_000, 15_000, effectiveFrom: scheduledAt)),
            CancellationToken.None);

        var ex = await Assert.ThrowsAsync<PaymentDomainException>(() =>
            upsertHandler.Handle(
                new UpsertSiteTariffCommand(SiteId, "MOTORCYCLE", BuildTwoBlockRequest(12_000, 18_000, effectiveFrom: scheduledAt)),
                CancellationToken.None));

        Assert.Equal("SCHEDULED_REVISION_CONFLICT", ex.Code);
        var mapped = PaymentExceptionMapper.CreateDefault().Map(ex);
        Assert.Equal(StatusCodes.Status409Conflict, mapped.Response.StatusCode);
    }

    [Fact]
    public async Task Upsert_InvalidInputs_RejectWithExpectedDomainCodes()
    {
        await using var db = CreateDbContext();
        var t0 = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        var clock = new MutableClock(t0);
        var repo = new SiteTariffRepository(db);
        var siteAccess = new StubOwnerSiteAccessPort(OwnerUserId, TenantId, SiteId);
        var upsertHandler = new UpsertSiteTariffCommandHandler(siteAccess, repo, clock);
        var mapper = PaymentExceptionMapper.CreateDefault();

        // Past effectiveFrom -> 400
        var pastEx = await Assert.ThrowsAsync<PaymentDomainException>(() =>
            upsertHandler.Handle(
                new UpsertSiteTariffCommand(SiteId, "CAR", BuildTwoBlockRequest(20_000, 30_000, effectiveFrom: t0.AddMinutes(-5))),
                CancellationToken.None));
        Assert.Equal("INVALID_EFFECTIVE_FROM", pastEx.Code);
        Assert.Equal(StatusCodes.Status400BadRequest, mapper.Map(pastEx).Response.StatusCode);

        // Unsupported vehicle type -> 400
        var vtEx = await Assert.ThrowsAsync<PricingDomainException>(() =>
            upsertHandler.Handle(
                new UpsertSiteTariffCommand(SiteId, "TRUCK", BuildTwoBlockRequest(20_000, 30_000)),
                CancellationToken.None));
        Assert.Equal("UNSUPPORTED_VEHICLE_TYPE", vtEx.Code);
        Assert.Equal(StatusCodes.Status400BadRequest, mapper.Map(vtEx).Response.StatusCode);

        // Overlapping blocks -> 422
        var overlapReq = new UpsertSiteTariffRequest(
            Name: "Bad Overlap",
            FreeParkingGraceMinutes: 15,
            TimeZoneId: "Asia/Ho_Chi_Minh",
            RoundingMode: "HALF_UP_THOUSAND",
            EffectiveFrom: null,
            TimeBlocks:
            [
                new TariffTimeBlockDto("DAY", "06:00", "19:00", 20_000),
                new TariffTimeBlockDto("NIGHT", "18:00", "06:00", 30_000)
            ]);
        var overlapEx = await Assert.ThrowsAsync<PricingDomainException>(() =>
            upsertHandler.Handle(new UpsertSiteTariffCommand(SiteId, "CAR", overlapReq), CancellationToken.None));
        Assert.Equal("OVERLAPPING_TIME_BLOCKS", overlapEx.Code);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, mapper.Map(overlapEx).Response.StatusCode);

        // Gap in 24h coverage -> 422
        var gapReq = new UpsertSiteTariffRequest(
            Name: "Bad Gap",
            FreeParkingGraceMinutes: 15,
            TimeZoneId: "Asia/Ho_Chi_Minh",
            RoundingMode: "HALF_UP_THOUSAND",
            EffectiveFrom: null,
            TimeBlocks:
            [
                new TariffTimeBlockDto("DAY", "06:00", "18:00", 20_000)
            ]);
        var gapEx = await Assert.ThrowsAsync<PricingDomainException>(() =>
            upsertHandler.Handle(new UpsertSiteTariffCommand(SiteId, "CAR", gapReq), CancellationToken.None));
        Assert.Equal("UNCOVERED_TIME_BLOCKS", gapEx.Code);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, mapper.Map(gapEx).Response.StatusCode);

        // Invalid timezone -> 422
        var tzReq = new UpsertSiteTariffRequest(
            Name: "Bad TZ",
            FreeParkingGraceMinutes: 15,
            TimeZoneId: "Mars/Olympus_Mons",
            RoundingMode: "HALF_UP_THOUSAND",
            EffectiveFrom: null,
            TimeBlocks: [new TariffTimeBlockDto("ALL_DAY", "00:00", "00:00", 20_000)]);
        var tzEx = await Assert.ThrowsAsync<PricingDomainException>(() =>
            upsertHandler.Handle(new UpsertSiteTariffCommand(SiteId, "CAR", tzReq), CancellationToken.None));
        Assert.Equal("INVALID_TIMEZONE", tzEx.Code);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, mapper.Map(tzEx).Response.StatusCode);
    }

    [Fact]
    public async Task OwnerScopeFailure_BlocksReadAndWriteBeforeDatabaseAccess()
    {
        await using var db = CreateDbContext();
        var clock = new MutableClock(DateTimeOffset.UtcNow);
        var repo = new SiteTariffRepository(db);
        var forbiddenAccess = new ThrowingOwnerSiteAccessPort("FORBIDDEN_SITE_SCOPE", "You do not own this parking lot.");

        var upsertHandler = new UpsertSiteTariffCommandHandler(forbiddenAccess, repo, clock);
        var getHandler = new GetSiteTariffsQueryHandler(forbiddenAccess, repo, clock);

        var writeEx = await Assert.ThrowsAsync<PaymentDomainException>(() =>
            upsertHandler.Handle(new UpsertSiteTariffCommand(SiteId, "CAR", BuildTwoBlockRequest(20_000, 30_000)), CancellationToken.None));
        Assert.Equal("FORBIDDEN_SITE_SCOPE", writeEx.Code);
        Assert.Empty(db.Tariffs);

        var readEx = await Assert.ThrowsAsync<PaymentDomainException>(() =>
            getHandler.Handle(new GetSiteTariffsQuery(SiteId, null, null), CancellationToken.None));
        Assert.Equal("FORBIDDEN_SITE_SCOPE", readEx.Code);
    }

    [Fact]
    public async Task SavedTariff_IsCompatibleWithReviewedTariffRepository_AndLegacyTariffStillResolves()
    {
        await using var db = CreateDbContext();
        var clock = new MutableClock(DateTimeOffset.UtcNow.AddMinutes(-5));
        var repo = new SiteTariffRepository(db);
        var siteAccess = new StubOwnerSiteAccessPort(OwnerUserId, TenantId, SiteId);

        // 1. Save via new Upsert handler and verify ReviewedTariffRepository parses it
        var upsertHandler = new UpsertSiteTariffCommandHandler(siteAccess, repo, clock);
        await upsertHandler.Handle(
            new UpsertSiteTariffCommand(SiteId, "CAR", BuildTwoBlockRequest(25_000, 35_000)),
            CancellationToken.None);

        var reviewedRepo = new ReviewedTariffRepository(db);
        var reviewed = await reviewedRepo.FindAsync(TenantId, SiteId, CancellationToken.None);
        Assert.NotNull(reviewed);
        Assert.Equal(25_000L, reviewed!.Value.Policy.TimeBlocks[0].RatePerHourVnd);

        // 2. Verify legacy Tariff row without any PolicyRevision still resolves via TariffPersistenceAdapter
        var legacySiteId = Guid.NewGuid();
        db.Tariffs.Add(new Tariff
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            SiteId = legacySiteId,
            Name = "Legacy Moto Tariff",
            VehicleType = "MOTORCYCLE",
            FreeParkingGraceMinutes = 15,
            TariffRulesJson = """{"timeZoneId":"Asia/Ho_Chi_Minh","roundingMode":"HALF_UP_THOUSAND","timeBlocks":[{"blockCode":"ALL_DAY","startTime":"00:00","endTime":"00:00","ratePerHourVnd":12000}]}""",
            IsActive = true
        });
        await db.SaveChangesAsync();

        var adapter = new TariffPersistenceAdapter(db, NullLogger<TariffPersistenceAdapter>.Instance, clock);
        var legacyPolicy = await adapter.GetActivePolicyAsync(TenantId, legacySiteId, PricingVehicleType.MOTORCYCLE);
        Assert.NotNull(legacyPolicy);
        Assert.Equal(1, legacyPolicy!.PolicyVersion);
        Assert.Equal(12_000L, legacyPolicy.TimeBlocks[0].RatePerHourVnd);
    }

    private sealed class MutableClock(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
        public void Set(DateTimeOffset value) => _now = value;
    }

    private sealed class StubOwnerSiteAccessPort(Guid userId, Guid tenantId, Guid siteId) : IOwnerSiteAccessPort
    {
        public Task<OwnerSiteScopeResult> ValidateOwnerSiteAsync(Guid requestedSiteId, CancellationToken ct) =>
            Task.FromResult(new OwnerSiteScopeResult(userId, tenantId, siteId));
    }

    private sealed class ThrowingOwnerSiteAccessPort(string code, string message) : IOwnerSiteAccessPort
    {
        public Task<OwnerSiteScopeResult> ValidateOwnerSiteAsync(Guid requestedSiteId, CancellationToken ct) =>
            throw new PaymentDomainException(code, message);
    }
}
