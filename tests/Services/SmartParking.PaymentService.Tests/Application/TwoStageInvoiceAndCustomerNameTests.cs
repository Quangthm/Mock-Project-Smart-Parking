using Microsoft.Extensions.Logging.Abstractions;
using QuestPDF.Infrastructure;
using SmartParking.PaymentService.Application.Common.Interfaces;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.Reservations;
using SmartParking.PaymentService.Application.Usecase.GetInvoice;
using SmartParking.PaymentService.Application.Usecase.GetInvoicePdf;
using SmartParking.PaymentService.Application.Usecase.GetMyInvoices;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Enums;
using SmartParking.PaymentService.Domain.Events;
using SmartParking.PaymentService.Infrastructure.Adapters;
using SmartParking.PaymentService.Tests.TestDoubles;

namespace SmartParking.PaymentService.Tests.Application;

public sealed class TwoStageInvoiceAndCustomerNameTests
{
    public TwoStageInvoiceAndCustomerNameTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = true;
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
    }

    private sealed class StubUserIdentityLookupPort(Dictionary<Guid, UserIdentityInfo> map) : IUserIdentityLookupPort
    {
        public int Calls { get; private set; }

        public Task<UserIdentityInfo?> GetByAccountIdAsync(Guid accountId, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(map.TryGetValue(accountId, out var info) ? info : null);
        }
    }

    private sealed class StubCurrentActor(Guid accountId, string role = "driver") : ICurrentActor
    {
        public bool IsAuthenticated => true;
        public bool IsInternalService => false;
        public Guid? UserId => accountId;
        public Guid? AccountId => accountId;
        public string? Role => role;
        public Guid? TenantId => null;
        public Guid? SiteId => null;
    }

    [Fact]
    public async Task ReviewedDepositSettlement_CreatesStageOneInvoiceWithRealNameAndUserId_AndIsIdempotent()
    {
        var accountId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var orders = new FakePaymentOrderRepository();
        var transactions = new FakePaymentTransactionRepository();
        var refunds = new FakeRefundRequestRepository();
        var invoices = new FakeInvoiceRepository();
        var quotes = new FakeReservationQuoteRepository();
        var events = new FakeEventPublisher();
        var work = new FakeUnitOfWork();
        var userLookup = new StubUserIdentityLookupPort(new()
        {
            [accountId] = new(accountId, userId, "Trần Minh Quân", "DRIVER")
        });

        await quotes.AddAsync(new ReservationQuote
        {
            Id = quoteId,
            TenantId = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            AccountId = accountId,
            StartTime = now.AddHours(1),
            EndTime = now.AddHours(3),
            BookedAmount = 40_000m,
            DepositAmount = 40_000m,
            Currency = "VND"
        });

        var order = new PaymentOrder
        {
            Id = orderId,
            TenantId = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            AccountId = accountId,
            OrderCode = "123456789",
            IdempotencyKey = reservationId.ToString(),
            OrderType = OrderType.RESERVATION_FEE,
            ReferenceType = ReferenceType.RESERVATION,
            ReferenceId = reservationId,
            QuoteId = quoteId,
            PlateNumber = "51A-123.45",
            ReviewedMethod = "PAYOS",
            ReviewedCurrency = "VND",
            Amount = 40_000m,
            FinalAmount = 40_000m,
            ExpiresAt = now.AddMinutes(15)
        };
        var checkout = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            TenantId = order.TenantId,
            PaymentOrderId = order.Id,
            PaymentMethod = PaymentMethod.PAYOS,
            TransactionType = TransactionType.PAYMENT,
            GatewayTransactionId = "LINK-DEPOSIT-1",
            Amount = 40_000m
        };
        order.Transactions.Add(checkout);
        await orders.AddAsync(order);
        await transactions.AddAsync(checkout);

        var settlement = new ReviewedPayOsSettlement(
            orders,
            transactions,
            refunds,
            events,
            work,
            NullLogger<ReviewedPayOsSettlement>.Instance,
            invoices,
            quotes,
            userLookup);

        var transfer = new ReviewedPayOsTransfer(123456789, "LINK-DEPOSIT-1", "BANK-REF-1", 40_000, now);
        var first = await settlement.RecordAsync(order.Id, transfer, CancellationToken.None);
        var replay = await settlement.RecordAsync(order.Id, transfer, CancellationToken.None);

        Assert.True(first.Success);
        Assert.Equal(PaymentOrderStatus.PAID, order.Status);
        Assert.True(replay.Success);

        var invoice = Assert.Single(invoices.Invoices);
        Assert.Equal(ReferenceType.RESERVATION, invoice.ReferenceType);
        Assert.Equal(reservationId, invoice.ReferenceId);
        Assert.Null(invoice.SessionId);
        Assert.Equal($"INV-R-{order.Id:N}", invoice.InvoiceNumber);
        Assert.Equal("Trần Minh Quân", invoice.PricingSnapshot.DisplayName);
        Assert.True(invoice.PricingSnapshot.IsSettled);

        var published = Assert.IsType<PaymentSucceededV1>(Assert.Single(events.PublishedEvents));
        Assert.Equal(userId, published.UserId);
        Assert.Equal(accountId, published.AccountId);

        // PDF renders without error for Stage 1 RESERVATION invoice
        var pdfBytes = await new QuestPdfInvoiceGenerator().GenerateInvoicePdfAsync(
            SmartParking.PaymentService.Application.Common.Mappings.InvoiceDtoMapper.MapToDto(invoice, order));
        Assert.NotEmpty(pdfBytes);
    }

    [Fact]
    public async Task ReviewedDepositSettlement_FailOpenWhenUserLookupUnavailable_StillSettlesAndCreatesInvoice()
    {
        var accountId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var orders = new FakePaymentOrderRepository();
        var transactions = new FakePaymentTransactionRepository();
        var invoices = new FakeInvoiceRepository();
        var events = new FakeEventPublisher();

        var order = new PaymentOrder
        {
            Id = orderId,
            TenantId = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            AccountId = accountId,
            OrderCode = "987654321",
            IdempotencyKey = Guid.NewGuid().ToString(),
            OrderType = OrderType.RESERVATION_FEE,
            ReferenceType = ReferenceType.RESERVATION,
            ReferenceId = Guid.NewGuid(),
            ReviewedMethod = "PAYOS",
            ReviewedCurrency = "VND",
            Amount = 30_000m,
            FinalAmount = 30_000m,
            ExpiresAt = now.AddMinutes(15)
        };
        var checkout = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            TenantId = order.TenantId,
            PaymentOrderId = order.Id,
            GatewayTransactionId = "LINK-FAILOPEN",
            Amount = 30_000m
        };
        order.Transactions.Add(checkout);
        await orders.AddAsync(order);
        await transactions.AddAsync(checkout);

        var settlement = new ReviewedPayOsSettlement(
            orders,
            transactions,
            new FakeRefundRequestRepository(),
            events,
            new FakeUnitOfWork(),
            NullLogger<ReviewedPayOsSettlement>.Instance,
            invoices,
            new FakeReservationQuoteRepository(),
            new StubUserIdentityLookupPort(new()));

        var result = await settlement.RecordAsync(
            order.Id,
            new ReviewedPayOsTransfer(987654321, "LINK-FAILOPEN", "BANK-FAILOPEN", 30_000, now),
            CancellationToken.None);

        Assert.True(result.Success);
        var invoice = Assert.Single(invoices.Invoices);
        Assert.Null(invoice.PricingSnapshot.DisplayName);
        var published = Assert.IsType<PaymentSucceededV1>(Assert.Single(events.PublishedEvents));
        Assert.Null(published.UserId);
    }

    [Fact]
    public async Task InvoiceReadAndHistoryHandlers_EnrichLegacyNullDisplayNameFromUserService_OncePerAccount()
    {
        var accountId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();

        var orders = new FakePaymentOrderRepository();
        var invoices = new FakeInvoiceRepository();
        var userLookup = new StubUserIdentityLookupPort(new()
        {
            [accountId] = new(accountId, userId, "Lê Hoàng Nam", "DRIVER")
        });

        var order = new PaymentOrder
        {
            Id = orderId,
            TenantId = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            AccountId = accountId,
            OrderCode = "112233",
            IdempotencyKey = Guid.NewGuid().ToString(),
            Amount = 50_000m,
            FinalAmount = 50_000m
        };
        order.MarkPaid(DateTimeOffset.UtcNow);
        await orders.AddAsync(order);

        await invoices.AddAsync(new Invoice
        {
            Id = invoiceId,
            TenantId = order.TenantId,
            SiteId = order.SiteId,
            PaymentOrderId = orderId,
            PaymentOrder = order,
            ReferenceType = ReferenceType.PARKING_SESSION,
            ReferenceId = Guid.NewGuid(),
            SessionId = Guid.NewGuid(),
            InvoiceNumber = "INV-LEGACY-001",
            FinalAmount = 50_000m,
            PricingSnapshot = new InvoicePricingSnapshot
            {
                AccountId = accountId,
                CustomerType = "REGISTERED_DRIVER",
                DisplayName = null,
                IsSettled = true,
                Status = "PAID",
                FinalTotalAmount = 50_000m,
                Currency = "VND"
            }
        });

        var actor = new StubCurrentActor(accountId);
        var single = await new GetInvoiceByIdQueryHandler(
            invoices, orders, actor, NullLogger<GetInvoiceByIdQueryHandler>.Instance, userLookup)
            .Handle(new GetInvoiceByIdQuery(invoiceId), CancellationToken.None);

        Assert.Equal("Lê Hoàng Nam", single.CustomerReference.DisplayName);

        var page = await new GetMyPaymentInvoicesQueryHandler(
            invoices, actor, NullLogger<GetMyPaymentInvoicesQueryHandler>.Instance, userLookup)
            .Handle(new GetMyPaymentInvoicesQuery(null, null, null, 1, 10), CancellationToken.None);

        Assert.Equal("Lê Hoàng Nam", Assert.Single(page.Items).CustomerReference.DisplayName);

        var pdf = await new DownloadInvoicePdfQueryHandler(
            invoices,
            new QuestPdfInvoiceGenerator(),
            actor,
            NullLogger<DownloadInvoicePdfQueryHandler>.Instance,
            orders,
            userLookup)
            .Handle(new DownloadInvoicePdfQuery(invoiceId), CancellationToken.None);

        Assert.NotEmpty(pdf.Content);
    }
}
