using Microsoft.Extensions.Logging.Abstractions;
using SmartParking.PaymentService.Application.Common.Interfaces;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.Common.Interfaces.Services;
using SmartParking.PaymentService.Application.DTOs.Refunds;
using SmartParking.PaymentService.Application.Usecase.PrepareParkingFeeOrder;
using SmartParking.PaymentService.Application.Usecase.Refunds;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Enums;
using SmartParking.PaymentService.Domain.Exceptions;
using SmartParking.PaymentService.Domain.Pricing;
using SmartParking.PaymentService.Tests.TestDoubles;
using Xunit;

namespace SmartParking.PaymentService.Tests.Application;

public sealed class AppealRefundsAndCoveredCheckoutTests
{
    [Fact]
    public async Task AC137_PrepareParkingFeeOrder_CoveredBaseFeeWithPenalty_ChargesFineOnly()
    {
        var tariffPort = new StubTariffPort();
        var orders = new FakePaymentOrderRepository();
        var invoices = new FakeInvoiceRepository();
        var uow = new FakeUnitOfWork();

        var handler = new PrepareParkingFeeOrderCommandHandler(
            tariffPort,
            new ParkingPricingCalculator(),
            orders,
            invoices,
            uow,
            NullLogger<PrepareParkingFeeOrderCommandHandler>.Instance,
            new FakeCurrentActor { IsInternalService = true });

        var result = await handler.Handle(new PrepareParkingFeeOrderCommand(
            TenantId: Guid.NewGuid(),
            SiteId: Guid.NewGuid(),
            SessionId: Guid.NewGuid(),
            VehicleType: "CAR",
            PlateNumber: "51A12345",
            EntryTime: DateTimeOffset.UtcNow.AddHours(-2),
            PricingCutoffAt: DateTimeOffset.UtcNow,
            AccountId: Guid.NewGuid(),
            PenaltyAmount: 35000m,
            PenaltyReason: "WRONG_BAY: Parked in EV slot",
            IdempotencyKey: "covered-fine-1",
            BaseFeeCovered: true), CancellationToken.None);

        Assert.Equal(0m, result.BaseParkingFee);
        Assert.Equal(35000m, result.PenaltyFee);
        Assert.Equal(35000m, result.FinalAmount);
        var savedOrder = Assert.Single(orders.Orders);
        Assert.Equal(35000m, savedOrder.FinalAmount);
    }

    [Fact]
    public async Task AC134_CreateAppealRefund_RejectsPendingOrUnknownTransaction()
    {
        var orders = new FakePaymentOrderRepository();
        var txRepo = new FakePaymentTransactionRepository();
        var refunds = new FakeRefundRequestRepository();
        var uow = new FakeUnitOfWork();
        var publisher = new FakeRefundPublisher();

        var tenantId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var txId = Guid.NewGuid();

        var pendingTx = new PaymentTransaction
        {
            Id = txId,
            TenantId = tenantId,
            PaymentOrderId = orderId,
            Amount = 50000m,
            PaymentMethod = PaymentMethod.PAYOS,
            Status = PaymentStatus.PENDING,
            CreatedAt = DateTimeOffset.UtcNow
        };
        var order = new PaymentOrder
        {
            Id = orderId,
            TenantId = tenantId,
            SiteId = Guid.NewGuid(),
            AccountId = accountId,
            OrderCode = "ORD-1",
            Amount = 50000m,
            FinalAmount = 50000m,
            Status = PaymentOrderStatus.PENDING,
            Transactions = [pendingTx]
        };
        await orders.AddAsync(order);
        await txRepo.AddAsync(pendingTx);

        var handler = new CreateAppealRefundCommandHandler(orders, txRepo, refunds, publisher, uow);

        var ex = await Assert.ThrowsAsync<PaymentDomainException>(() => handler.Handle(
            new CreateAppealRefundCommand(new CreateAppealRefundRequestDto(
                Guid.NewGuid(), tenantId, order.SiteId, accountId, orderId, txId, 20000m,
                "PAID_PARKING_FEE", "Pending order cannot refund", null, "appeal-ref-pending")),
            CancellationToken.None));

        Assert.Equal("TRANSACTION_NOT_SETTLED", ex.Code);
        Assert.Empty(refunds.RefundRequests);
    }

    [Fact]
    public async Task AC136_MultiplePartialAppealRefunds_RespectCollectedCapAndIdempotency()
    {
        var orders = new FakePaymentOrderRepository();
        var txRepo = new FakePaymentTransactionRepository();
        var refunds = new FakeRefundRequestRepository();
        var uow = new FakeUnitOfWork();
        var publisher = new FakeRefundPublisher();

        var tenantId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var txId = Guid.NewGuid();

        var settledTx = new PaymentTransaction
        {
            Id = txId,
            TenantId = tenantId,
            PaymentOrderId = orderId,
            Amount = 50000m,
            PaymentMethod = PaymentMethod.PAYOS,
            Status = PaymentStatus.SUCCESS,
            PaidAt = DateTimeOffset.UtcNow
        };
        var order = new PaymentOrder
        {
            Id = orderId,
            TenantId = tenantId,
            SiteId = Guid.NewGuid(),
            AccountId = accountId,
            OrderCode = "ORD-2",
            Amount = 50000m,
            FinalAmount = 50000m,
            Status = PaymentOrderStatus.PAID,
            Transactions = [settledTx]
        };
        await orders.AddAsync(order);
        await txRepo.AddAsync(settledTx);

        var handler = new CreateAppealRefundCommandHandler(orders, txRepo, refunds, publisher, uow);

        // First partial refund: 30,000 VND
        var first = await handler.Handle(new CreateAppealRefundCommand(new CreateAppealRefundRequestDto(
            Guid.NewGuid(), tenantId, order.SiteId, accountId, orderId, txId, 30000m,
            "PAID_CHECKOUT_FINE", "Fine #1 waived", null, "idem-r-1")), CancellationToken.None);
        Assert.Equal("REFUND_REQUESTED", first.Status);
        Assert.False(first.IsReplayed);

        // Replay of first refund key returns existing without double counting
        var replay = await handler.Handle(new CreateAppealRefundCommand(new CreateAppealRefundRequestDto(
            Guid.NewGuid(), tenantId, order.SiteId, accountId, orderId, txId, 30000m,
            "PAID_CHECKOUT_FINE", "Fine #1 waived", null, "idem-r-1")), CancellationToken.None);
        Assert.Equal(first.RefundRequestId, replay.RefundRequestId);
        Assert.True(replay.IsReplayed);

        // Second refund of 25,000 exceeds remaining 20,000 cap (30k + 25k > 50k collected)
        var capEx = await Assert.ThrowsAsync<PaymentDomainException>(() => handler.Handle(
            new CreateAppealRefundCommand(new CreateAppealRefundRequestDto(
                Guid.NewGuid(), tenantId, order.SiteId, accountId, orderId, txId, 25000m,
                "PAID_CHECKOUT_FINE", "Fine #2 exceeds balance", null, "idem-r-2")),
            CancellationToken.None));
        Assert.Equal("REFUND_BALANCE_EXCEEDED", capEx.Code);

        // Exact remaining balance (20,000) succeeds cleanly
        var second = await handler.Handle(new CreateAppealRefundCommand(new CreateAppealRefundRequestDto(
            Guid.NewGuid(), tenantId, order.SiteId, accountId, orderId, txId, 20000m,
            "PAID_CHECKOUT_FINE", "Fine #2 exact balance", null, "idem-r-2")), CancellationToken.None);
        Assert.Equal(2, refunds.RefundRequests.Count);
        Assert.Equal(20000m, second.Amount);

        // Transition lifecycle REFUND_REQUESTED -> REFUND_APPROVED -> REFUND_SUBMITTED -> REFUND_COMPLETED
        var transition = new TransitionRefundCommandHandler(refunds, publisher, uow);
        var approved = await transition.Handle(new TransitionRefundCommand(first.RefundRequestId, Guid.NewGuid(), true, "REFUND_APPROVED", true), CancellationToken.None);
        Assert.Equal("REFUND_APPROVED", approved.Status);
    }

    [Fact]
    public async Task TransitionRefund_EnforcesTenantAndSiteScope_AndValidator()
    {
        var orders = new FakePaymentOrderRepository();
        var txRepo = new FakePaymentTransactionRepository();
        var refunds = new FakeRefundRequestRepository();
        var uow = new FakeUnitOfWork();
        var publisher = new FakeRefundPublisher();

        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var otherSiteId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var txId = Guid.NewGuid();

        var order = new PaymentOrder
        {
            Id = orderId,
            TenantId = tenantId,
            SiteId = siteId,
            AccountId = accountId,
            OrderCode = "ORD-SCOPE",
            Amount = 40000m,
            FinalAmount = 40000m,
            Status = PaymentOrderStatus.PAID
        };
        await orders.AddAsync(order);
        var refund = RefundRequest.ForAppealRefund(tenantId, orderId, txId, Guid.NewGuid(), 10000m, "PAID_PARKING_FEE", "Double charge", null, "scope-key-1", DateTimeOffset.UtcNow);
        refund.PaymentOrder = order;
        await refunds.AddAsync(refund);

        var wrongOpActor = new FakeCurrentActor { Role = "OPERATOR", TenantId = tenantId, SiteId = otherSiteId };
        var wrongOpHandler = new TransitionRefundCommandHandler(refunds, publisher, uow, wrongOpActor);
        var opEx = await Assert.ThrowsAsync<PaymentDomainException>(() =>
            wrongOpHandler.Handle(new TransitionRefundCommand(refund.Id, Guid.NewGuid(), false, "REFUND_APPROVED", true), CancellationToken.None));
        Assert.Equal(PaymentDomainException.OperatorSiteMismatch, opEx.Code);

        var wrongOwnerActor = new FakeCurrentActor { Role = "OWNER", TenantId = otherTenantId };
        var wrongOwnerHandler = new TransitionRefundCommandHandler(refunds, publisher, uow, wrongOwnerActor);
        var ownerEx = await Assert.ThrowsAsync<PaymentDomainException>(() =>
            wrongOwnerHandler.Handle(new TransitionRefundCommand(refund.Id, Guid.NewGuid(), true, "REFUND_APPROVED", false), CancellationToken.None));
        Assert.Equal(PaymentDomainException.CrossTenantAccessDenied, ownerEx.Code);

        // Authorized operator transitions cleanly and HandledByOwner reflects verified role (false), not spoofed bool
        var okOpActor = new FakeCurrentActor { Role = "OPERATOR", TenantId = tenantId, SiteId = siteId };
        var okOpHandler = new TransitionRefundCommandHandler(refunds, publisher, uow, okOpActor);
        var res = await okOpHandler.Handle(new TransitionRefundCommand(refund.Id, Guid.NewGuid(), false, "REFUND_APPROVED", true), CancellationToken.None);
        Assert.Equal("REFUND_APPROVED", res.Status);
        Assert.False(res.HandledByOwner);

        var validator = new TransitionRefundCommandValidator();
        Assert.False(validator.Validate(new TransitionRefundCommand(refund.Id, Guid.NewGuid(), false, "BOGUS_STATUS", false)).IsValid);
        Assert.True(validator.Validate(new TransitionRefundCommand(refund.Id, Guid.NewGuid(), false, "REFUND_SUBMITTED", false)).IsValid);
    }

    [Fact]
    public async Task OperatorSiteAccessHttpAdapter_And_CurrentActorAdapter_EnforceProductionSafety()
    {
        var siteId = Guid.NewGuid();
        var otherSite = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        // 1. CurrentActorAdapter ignores X-Actor-SiteId in non-Development
        var prodCtx = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        prodCtx.Request.Headers["X-Actor-SiteId"] = otherSite.ToString();
        var prodAccessor = new Microsoft.AspNetCore.Http.HttpContextAccessor { HttpContext = prodCtx };
        var prodActor = new SmartParking.PaymentService.Infrastructure.Adapters.CurrentActorAdapter(
            prodAccessor, new StubHostEnv("Production"));
        Assert.Null(prodActor.SiteId);

        // 2. OperatorSiteAccessHttpAdapter verifies UserService /api/operators/me cleanly & handles errors
        prodCtx.Request.Headers.Authorization = "Bearer valid-jwt";
        var okHandler = new StubHttpHandler((_, _) => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(new
            {
                success = true,
                data = new[] { new { siteId, tenantId } }
            }), System.Text.Encoding.UTF8, "application/json")
        }));
        var adapter = new SmartParking.PaymentService.Infrastructure.Adapters.Outbound.OperatorSiteAccessHttpAdapter(
            new HttpClient(okHandler) { BaseAddress = new Uri("https://user.test") },
            prodAccessor);

        await adapter.ValidateOperatorSiteAsync(siteId, tenantId);

        var wrongSiteEx = await Assert.ThrowsAsync<PaymentDomainException>(() => adapter.ValidateOperatorSiteAsync(otherSite, tenantId));
        Assert.Equal(PaymentDomainException.OperatorSiteMismatch, wrongSiteEx.Code);

        var badJsonHandler = new StubHttpHandler((_, _) => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("{bad-json", System.Text.Encoding.UTF8, "application/json")
        }));
        var badJsonAdapter = new SmartParking.PaymentService.Infrastructure.Adapters.Outbound.OperatorSiteAccessHttpAdapter(
            new HttpClient(badJsonHandler) { BaseAddress = new Uri("https://user.test") },
            prodAccessor);
        var unavailEx = await Assert.ThrowsAsync<PaymentDomainException>(() => badJsonAdapter.ValidateOperatorSiteAsync(siteId, tenantId));
        Assert.Equal("IDENTITY_UNAVAILABLE", unavailEx.Code);
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }

    private sealed class StubHostEnv(string envName) : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = envName;
        public string ApplicationName { get; set; } = "PaymentTest";
        public string ContentRootPath { get; set; } = ".";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed class StubTariffPort : IParkingTariffPort
    {
        public Task<PricingPolicySnapshot?> GetActivePolicyAsync(Guid tenantId, Guid siteId, PricingVehicleType vehicleType, CancellationToken cancellationToken = default) =>
            Task.FromResult<PricingPolicySnapshot?>(null);
    }

    private sealed class FakeRefundPublisher : IRefundNotificationPublisher
    {
        public int PublishCount { get; private set; }
        public Task PublishRefundStatusChangedAsync(Guid refundRequestId, Guid tenantId, Guid paymentOrderId,
            string? sourceReferenceType, Guid? sourceReferenceId, string status, decimal amount,
            Guid? driverAccountId, DateTimeOffset occurredAt, CancellationToken ct = default)
        {
            PublishCount++;
            return Task.CompletedTask;
        }
    }
}
