using System.Reflection;
using System.Text.Json;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Passes;
using SmartParking.OperationService.Domain.PassPlans;

namespace SmartParking.OperationService.Tests.PassPlans;

public sealed class RecordPassSubscriptionPaymentHandlerTests
{
    [Fact]
    public async Task Handle_activates_pass_from_persisted_pascal_case_plan_snapshot()
    {
        var now = new DateTimeOffset(2026, 12, 1, 10, 15, 0, TimeSpan.Zero);
        var admittedAt = now.AddMinutes(-10);
        var accountId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var transactionId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var plate = "18BA03597";
        var plan = new PassPlanSnapshot(
            Guid.NewGuid(),
            1,
            "MONTHLY",
            "WHEN_SPACE_AVAILABLE",
            siteId,
            null,
            "MOTORCYCLE",
            "UTC",
            JsonSerializer.SerializeToElement(new Dictionary<string, bool>()),
            JsonSerializer.SerializeToElement(new Dictionary<string, int>()));
        var request = PassSubscriptionRequest.Admit(
            requestId,
            Guid.NewGuid(),
            accountId,
            Guid.NewGuid(),
            "fingerprint",
            tenantId,
            siteId,
            Guid.NewGuid(),
            plate,
            "MOTORCYCLE",
            plan.PlanId,
            plan.PlanRevision,
            Guid.NewGuid(),
            1,
            2_000m,
            "VND",
            15,
            JsonSerializer.Serialize(plan),
            "{}",
            admittedAt);
        var decisionAt = admittedAt.AddSeconds(1);
        Assert.True(request.AcceptDecision(
            request.AttemptId,
            request.AttemptNumber,
            Guid.NewGuid(),
            decisionAt,
            true,
            decisionAt));
        request.RecordPaymentOrder(orderId, now.AddMinutes(10));

        SubscribedVehicleRecord? subscribedVehicle = null;
        var saveCount = 0;
        var commitCount = 0;
        var transaction = Stub<IUnitOfWorkTransaction>((name, _) =>
        {
            if (name == "CommitAsync")
            {
                commitCount++;
                return Task.CompletedTask;
            }
            if (name == "DisposeAsync") return ValueTask.CompletedTask;
            throw new InvalidOperationException($"Unexpected transaction call: {name}");
        });
        var work = Stub<IUnitOfWork>((name, _) =>
        {
            if (name == "BeginTransactionAsync") return Task.FromResult(transaction);
            if (name == "SaveChangesAsync")
            {
                saveCount++;
                return Task.FromResult(1);
            }
            throw new InvalidOperationException($"Unexpected unit-of-work call: {name}");
        });
        var requests = Stub<IPassSubscriptionRequestRepository>((name, args) =>
        {
            if (name == "FindOwnAsync") return Task.FromResult<PassSubscriptionRequest?>(request);
            if (name == "LockVehicleAsync")
            {
                Assert.Equal(new object?[] { tenantId, siteId, plate }, args![..3]);
                return Task.CompletedTask;
            }
            if (name == "LockAsync")
            {
                Assert.Equal(request.Id, args![0]);
                return Task.FromResult<PassSubscriptionRequest?>(request);
            }
            if (name == "AddSubscribedVehicle")
            {
                subscribedVehicle = Assert.IsType<SubscribedVehicleRecord>(args![0]);
                return null;
            }
            throw new InvalidOperationException($"Unexpected request repository call: {name}");
        });
        var latePayments = Stub<IPassLatePaymentReconciler>((name, _) =>
            throw new InvalidOperationException($"Unexpected late payment call: {name}"));
        var handler = new RecordPassSubscriptionPaymentHandler(
            requests,
            latePayments,
            work,
            new FixedTimeProvider(now));

        await handler.Handle(new RecordPassSubscriptionPaymentCommand(
            eventId,
            orderId,
            transactionId,
            tenantId,
            siteId,
            accountId,
            requestId,
            "MONTHLY_PASS",
            plate,
            2_000m,
            "VND",
            now.AddMinutes(-1)), CancellationToken.None);

        Assert.Equal("ACTIVE", request.State);
        Assert.Equal(eventId, request.PaymentEventId);
        Assert.Equal(transactionId, request.PaymentTransactionId);
        Assert.NotNull(subscribedVehicle);
        Assert.Equal(request.Id, subscribedVehicle.SubscriptionId);
        Assert.Equal(tenantId, subscribedVehicle.TenantId);
        Assert.Equal(siteId, subscribedVehicle.SiteId);
        Assert.Equal(plate, subscribedVehicle.LicensePlate);
        Assert.Equal(transactionId, subscribedVehicle.TransactionId);
        Assert.Equal(request.ActiveAt, subscribedVehicle.ActiveAt);
        Assert.Equal(request.ExpireAt, subscribedVehicle.ExpireAt);
        Assert.Equal(1, saveCount);
        Assert.Equal(1, commitCount);
    }

    private static T Stub<T>(Func<string, object?[]?, object?> call) where T : class
    {
        var proxy = DispatchProxy.Create<T, PortStub>();
        ((PortStub)(object)proxy).Call = call;
        return proxy;
    }

    public class PortStub : DispatchProxy
    {
        public Func<string, object?[]?, object?> Call { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            Call(targetMethod!.Name, args);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
