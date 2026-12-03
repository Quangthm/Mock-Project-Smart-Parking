using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.API;
using SmartParking.OperationService.Application.Passes;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.PassPlans;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;

namespace SmartParking.OperationService.Tests.PassPlans;

public sealed class PassSubscriptionRequestRepositoryTests
{
    [Fact]
    public async Task ListOwn_returns_activated_passes_and_unexpired_pending_requests_for_only_that_account()
    {
        var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var accountId = Guid.NewGuid();
        await using var db = CreateDbContext();
        db.PassSubscriptionRequests.AddRange(
            CreateRequest(accountId, now.AddDays(-1), "51A12345", activate: true),
            CreateRequest(accountId, now.AddSeconds(-10), "51B12345"),
            CreateRequest(accountId, now.AddMinutes(-2), "51C12345"),
            CreateRequest(Guid.NewGuid(), now.AddSeconds(-10), "51D12345", activate: true));
        await db.SaveChangesAsync();

        var results = await new PassSubscriptionRequestRepository(db).ListOwnAsync(accountId, now, CancellationToken.None);

        Assert.Equal(2, results.Count);
        Assert.Contains(results, request => request.State == "ACTIVE" && request.LicensePlate == "51A12345");
        Assert.Contains(results, request => request.State == "PENDING_AUTHORIZATION" && request.LicensePlate == "51B12345");
        Assert.DoesNotContain(results, request => request.LicensePlate is "51C12345" or "51D12345");
    }

    [Fact]
    public async Task List_handler_returns_only_the_authenticated_accounts_activated_passes()
    {
        var accountId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var db = CreateDbContext();
        var ownPass = CreateRequest(accountId, now.AddDays(-1), "51A12345", activate: true);
        var otherPass = CreateRequest(Guid.NewGuid(), now.AddDays(-1), "51B12345", activate: true);
        db.PassSubscriptionRequests.AddRange(
            ownPass,
            otherPass);
        db.SubscribedVehicles.AddRange(CreateSubscribedVehicle(ownPass), CreateSubscribedVehicle(otherPass));
        await db.SaveChangesAsync();

        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", Guid.NewGuid().ToString()),
            new Claim("account_id", accountId.ToString()),
            new Claim("role", "driver")
        ], "test"));
        var actor = new HttpCurrentActor(new HttpContextAccessor { HttpContext = context });
        var vehicleOwner = new FakePassVehicleOwner(
            new PassRegisteredVehicle(ownPass.VehicleId, ownPass.LicensePlate, ownPass.VehicleType));
        var handler = new ListOwnPassSubscriptionsHandler(
            actor, new PassSubscriptionRequestRepository(db), vehicleOwner, TimeProvider.System);

        var results = await handler.Handle(new ListOwnPassSubscriptionsQuery(), CancellationToken.None);

        var pass = Assert.Single(results);
        Assert.Equal(ownPass.Id, pass.RequestId);
        Assert.Equal(ownPass.SiteId, pass.SiteId);
        Assert.Equal(ownPass.VehicleId, pass.VehicleId);
        Assert.Equal("MONTHLY", pass.ProductType);
        Assert.Equal("51A12345", pass.LicensePlate);
        Assert.Equal(ownPass.Amount, pass.Amount);
        Assert.NotNull(pass.PaymentOrderId);
        Assert.Equal(ownPass.PaymentOrderId, pass.PaymentOrderId);
    }

    [Fact]
    public async Task ListActiveSubscribedVehicles_returns_current_rows_matching_registered_plates()
    {
        var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        await using var db = CreateDbContext();
        db.SubscribedVehicles.AddRange(
            new SubscribedVehicleRow
            {
                SubscriptionId = Guid.NewGuid(),
                LicensePlate = "51A-12345",
                ActiveAt = now.AddDays(-1),
                ExpireAt = now.AddDays(1)
            },
            new SubscribedVehicleRow
            {
                SubscriptionId = Guid.NewGuid(),
                LicensePlate = "51A12345",
                ActiveAt = now.AddDays(-2),
                ExpireAt = now.AddDays(-1)
            },
            new SubscribedVehicleRow
            {
                SubscriptionId = Guid.NewGuid(),
                LicensePlate = "51B12345",
                ActiveAt = now.AddDays(-1),
                ExpireAt = now.AddDays(1)
            });
        await db.SaveChangesAsync();

        var results = await new PassSubscriptionRequestRepository(db)
            .ListActiveSubscribedVehiclesAsync(["51A12345"], now, CancellationToken.None);

        var vehicle = Assert.Single(results);
        Assert.Equal("51A-12345", vehicle.LicensePlate);
    }

    [Fact]
    public async Task HasCurrentOrPendingCoverage_detects_active_and_pending_passes()
    {
        var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        await using var db = CreateDbContext();
        db.SubscribedVehicles.Add(new SubscribedVehicleRow
        {
            SubscriptionId = Guid.NewGuid(),
            TenantId = tenantId,
            SiteId = siteId,
            LicensePlate = "51A12345",
            VehicleType = "CAR",
            TransactionId = Guid.NewGuid(),
            ActiveAt = now.AddDays(-1),
            ExpireAt = now.AddDays(1)
        });
        db.PassSubscriptionRequests.Add(CreateRequest(
            Guid.NewGuid(), now.AddSeconds(-10), "51B12345", tenantId, siteId));
        await db.SaveChangesAsync();
        var repository = new PassSubscriptionRequestRepository(db);

        Assert.True(await repository.HasCurrentOrPendingCoverageAsync(
            tenantId, siteId, "51A12345", now, CancellationToken.None));
        Assert.True(await repository.HasCurrentOrPendingCoverageAsync(
            tenantId, siteId, "51B12345", now, CancellationToken.None));
        Assert.False(await repository.HasCurrentOrPendingCoverageAsync(
            tenantId, siteId, "51C12345", now, CancellationToken.None));
    }

    private static ReservationDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<ReservationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ReservationDbContext(options);
    }

    private static PassSubscriptionRequest CreateRequest(
        Guid accountId,
        DateTimeOffset admittedAt,
        string plate,
        Guid? tenantId = null,
        Guid? siteId = null,
        bool activate = false)
    {
        var effectiveTenantId = tenantId ?? Guid.NewGuid();
        var effectiveSiteId = siteId ?? Guid.NewGuid();
        var planId = Guid.NewGuid();
        var snapshotJson = JsonSerializer.Serialize(new PassPlanSnapshot(
            planId,
            1,
            "MONTHLY",
            "WHEN_SPACE_AVAILABLE",
            effectiveSiteId,
            null,
            "CAR",
            "UTC",
            JsonSerializer.SerializeToElement(new Dictionary<string, string>()),
            JsonSerializer.SerializeToElement(new Dictionary<string, string>())));
        var request = PassSubscriptionRequest.Admit(
            Guid.NewGuid(), Guid.NewGuid(), accountId, Guid.NewGuid(), "fingerprint",
            effectiveTenantId, effectiveSiteId, Guid.NewGuid(), plate, "CAR",
            planId, 1, Guid.NewGuid(), 1, 100_000, "VND", 15, snapshotJson, "{}", admittedAt);

        if (activate)
        {
            var authorizedAt = admittedAt.AddSeconds(1);
            Assert.True(request.AcceptDecision(
                request.AttemptId, request.AttemptNumber, Guid.NewGuid(), authorizedAt, true, authorizedAt));
            var paymentExpiresAt = admittedAt.AddMinutes(15);
            request.RecordPaymentOrder(Guid.NewGuid(), paymentExpiresAt);
            Assert.True(request.Activate(
                Guid.NewGuid(), Guid.NewGuid(), authorizedAt.AddSeconds(1),
                authorizedAt.AddMonths(1), authorizedAt.AddSeconds(1)));
        }

        return request;
    }

    private static SubscribedVehicleRow CreateSubscribedVehicle(PassSubscriptionRequest request)
    {
        Assert.NotNull(request.ActiveAt);
        Assert.NotNull(request.ExpireAt);
        return new SubscribedVehicleRow
        {
            SubscriptionId = request.Id,
            TenantId = request.TenantId,
            SiteId = request.SiteId,
            LicensePlate = request.LicensePlate,
            VehicleType = request.VehicleType,
            TransactionId = request.PaymentTransactionId!.Value,
            ActiveAt = request.ActiveAt.Value,
            ExpireAt = request.ExpireAt.Value
        };
    }

    private sealed class FakePassVehicleOwner(params PassRegisteredVehicle[] vehicles) : IPassVehicleOwner
    {
        public Task<IReadOnlyList<PassRegisteredVehicle>> ListOwnVehiclesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PassRegisteredVehicle>>(vehicles);

        public Task<PassVehicleBinding> ResolveForPassAsync(Guid accountId, Guid vehicleId, CancellationToken ct) =>
            throw new NotImplementedException();
    }
}
