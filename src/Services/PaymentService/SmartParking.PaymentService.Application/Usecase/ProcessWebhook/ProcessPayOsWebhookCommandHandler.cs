using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.PaymentService.Application.Common.Interfaces;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Reservations;
using SmartParking.PaymentService.Application.Usecase.PassPlans;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Enums;
using SmartParking.PaymentService.Domain.Events;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;

namespace SmartParking.PaymentService.Application.Usecase.ProcessWebhook;

public class ProcessPayOsWebhookCommandHandler : IRequestHandler<ProcessPayOsWebhookCommand, ProcessPayOsWebhookResult>
{
    private readonly IPaymentGatewayPort _gatewayPort;
    private readonly IProviderWebhookRepository _webhookRepository;
    private readonly IPaymentOrderRepository _orderRepository;
    private readonly IPaymentTransactionRepository _transactionRepository;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ReviewedPayOsSettlement _reviewedSettlement;
    private readonly IEventPublisher _eventPublisher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ProcessPayOsWebhookCommandHandler> _logger;
    private readonly IUserIdentityLookupPort? _userIdentityPort;

    public ProcessPayOsWebhookCommandHandler(
        IPaymentGatewayPort gatewayPort,
        IProviderWebhookRepository webhookRepository,
        IPaymentOrderRepository orderRepository,
        IPaymentTransactionRepository transactionRepository,
        IInvoiceRepository invoiceRepository,
        ReviewedPayOsSettlement reviewedSettlement,
        IEventPublisher eventPublisher,
        IUnitOfWork unitOfWork,
        ILogger<ProcessPayOsWebhookCommandHandler> logger,
        IUserIdentityLookupPort? userIdentityPort = null)
    {
        _gatewayPort = gatewayPort;
        _webhookRepository = webhookRepository;
        _orderRepository = orderRepository;
        _transactionRepository = transactionRepository;
        _invoiceRepository = invoiceRepository;
        _reviewedSettlement = reviewedSettlement;
        _eventPublisher = eventPublisher;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _userIdentityPort = userIdentityPort;
    }

    public async Task<ProcessPayOsWebhookResult> Handle(ProcessPayOsWebhookCommand request, CancellationToken cancellationToken)
    {
        // 1. Resolve the order FIRST (via a non-verifying parse). The order code is the
        //    routing fact used by the gateway adapter to look up the exact mode/checksum-key
        //    binding captured when the checkout was signed.
        var envelope = _gatewayPort.ParseWebhookEnvelope(request.RawPayload);
        var order = envelope.OrderCode == 0
            ? null
            : await _orderRepository.GetByOrderCodeAsync(
                envelope.OrderCode.ToString(System.Globalization.CultureInfo.InvariantCulture),
                cancellationToken);

        // 2. Verify and parse the payload. The adapter trusts the checkout-time binding for
        //    this order code. Missing bindings are rejected by the store-backed adapter.
        var parseResult = await _gatewayPort.VerifyAndParseWebhookAsync(
            request.RawPayload, request.Signature, order?.CreatedAt, cancellationToken);
        if (!parseResult.IsValidSignature)
        {
            _logger.LogWarning("PayOS webhook rejected. Code {ErrorCode}, trace {TraceId}",
                "INVALID_WEBHOOK_SIGNATURE", System.Diagnostics.Activity.Current?.Id);
            return new ProcessPayOsWebhookResult(false, "The webhook signature is invalid.", "INVALID_WEBHOOK_SIGNATURE");
        }

        // Defense in depth: the verified payload must describe the order that was resolved
        // for key selection. A mismatch is treated as an invalid callback.
        if (order is not null && parseResult.OrderCode != envelope.OrderCode)
        {
            _logger.LogWarning(
                "Webhook order code mismatch: envelope reported {EnvelopeCode} but verified payload reported {PayloadCode}.",
                envelope.OrderCode,
                parseResult.OrderCode);
            return new ProcessPayOsWebhookResult(false, "The webhook signature is invalid.", "INVALID_WEBHOOK_SIGNATURE");
        }

        _logger.LogInformation("PayOS webhook signature verified. OrderCode {OrderCode}, trace {TraceId}",
            parseResult.OrderCode, System.Diagnostics.Activity.Current?.Id);
        var reviewedId = await _orderRepository.FindReviewedOrderIdAsync(parseResult.OrderCode.ToString(), cancellationToken);
        if (reviewedId is Guid orderId)
        {
            _logger.LogInformation("PayOS webhook selected reviewed settlement. OrderCode {OrderCode}, PaymentOrderId {PaymentOrderId}",
                parseResult.OrderCode, orderId);
            var transfer = new ReviewedPayOsTransfer(parseResult.OrderCode, parseResult.GatewayTransactionId,
                parseResult.BankReference, parseResult.AmountVnd, parseResult.VerifiedTransferTime, parseResult.EvidenceFailure);
            return await _reviewedSettlement.RecordAsync(orderId, transfer, cancellationToken);
        }

        _logger.LogInformation("PayOS webhook selected legacy settlement. OrderCode {OrderCode}", parseResult.OrderCode);
        var eventId = parseResult.BankReference ?? parseResult.GatewayTransactionId ?? parseResult.OrderCode.ToString();

        // 3. Check duplicate webhook idempotency
        var existingWebhook = await _webhookRepository.GetByProviderAndEventIdAsync("PAYOS", eventId, cancellationToken);
        if (existingWebhook != null && existingWebhook.ProcessingState == WebhookProcessingState.PROCESSED)
        {
            _logger.LogInformation("Legacy PayOS webhook replay. OrderCode {OrderCode}", parseResult.OrderCode);
            return new ProcessPayOsWebhookResult(true, "The webhook was already processed successfully (Idempotent replay).");
        }

        if (existingWebhook == null)
        {
            existingWebhook = new ProviderWebhook
            {
                Provider = "PAYOS",
                ProviderEventId = eventId,
                ProcessingState = WebhookProcessingState.PENDING,
                Payload = request.RawPayload,
                ReceivedAt = DateTimeOffset.UtcNow
            };
            await _webhookRepository.AddAsync(existingWebhook, cancellationToken);
        }

        // 4. Reject callbacks for unknown orders without mutating any financial state.
        if (order == null)
        {
            _logger.LogWarning("Legacy PayOS webhook rejected. OrderCode {OrderCode}, code {ErrorCode}", parseResult.OrderCode, "ORDER_NOT_FOUND");
            existingWebhook.MarkFailed();
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return new ProcessPayOsWebhookResult(false, $"No payment order was found for order code {parseResult.OrderCode}.", "ORDER_NOT_FOUND");
        }

        _logger.LogInformation("Legacy PayOS order matched. OrderCode {OrderCode}, PaymentOrderId {PaymentOrderId}", order.OrderCode, order.Id);
        // 5. Validate amount
        if ((long)order.FinalAmount != parseResult.AmountVnd)
        {
            _logger.LogWarning("Legacy PayOS webhook rejected. OrderCode {OrderCode}, code {ErrorCode}, expected VND {ExpectedAmount}, received VND {TransferredAmount}",
                order.OrderCode, "AMOUNT_MISMATCH", order.FinalAmount, parseResult.AmountVnd);

            existingWebhook.MarkFailed();
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return new ProcessPayOsWebhookResult(false, "The payment amount does not match the order amount.", "AMOUNT_MISMATCH");
        }

        // 6. Update state on SUCCESS
        if (parseResult.PaymentStatus == "SUCCESS")
        {
            var now = DateTimeOffset.UtcNow;
            var isAlreadySettled = order.Transactions.Any(t =>
                t.Status == PaymentStatus.SUCCESS &&
                !string.IsNullOrWhiteSpace(parseResult.GatewayTransactionId) &&
                t.GatewayTransactionId == parseResult.GatewayTransactionId);

            if (isAlreadySettled)
            {
                _logger.LogInformation("Legacy PayOS checkout already settled. OrderCode {OrderCode}, PaymentOrderId {PaymentOrderId}",
                    order.OrderCode, order.Id);
                existingWebhook.MarkProcessed();
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                return new ProcessPayOsWebhookResult(true, "Transaction already settled successfully (Idempotent replay).");
            }

            var isLateOrExtra = order.Status == PaymentOrderStatus.PAID ||
                                order.Status == PaymentOrderStatus.CANCELLED ||
                                order.IsExpired(now);
            var canIssueMonthlyPassInvoice = MonthlyPassInvoice.CanIssue(order, parseResult.AmountVnd, parseResult.TransactionTime, now);

            // Find pending transaction matching gatewayTx or first pending attempt for this order
            var tx = order.Transactions.FirstOrDefault(t =>
                t.Status == PaymentStatus.PENDING &&
                (string.IsNullOrWhiteSpace(t.GatewayTransactionId) ||
                 string.IsNullOrWhiteSpace(parseResult.GatewayTransactionId) ||
                 t.GatewayTransactionId == parseResult.GatewayTransactionId))
                ?? order.Transactions.FirstOrDefault(t => t.Status == PaymentStatus.PENDING);

            if (tx == null)
            {
                tx = new PaymentTransaction
                {
                    Id = Guid.NewGuid(),
                    TenantId = order.TenantId,
                    PaymentOrderId = order.Id,
                    TransactionType = TransactionType.PAYMENT,
                    PaymentMethod = PaymentMethod.PAYOS,
                    GatewayTransactionId = parseResult.GatewayTransactionId,
                    Amount = parseResult.AmountVnd,
                    Status = PaymentStatus.PENDING,
                    CreatedAt = now
                };
                await _transactionRepository.AddAsync(tx, cancellationToken);
            }

            tx.MarkSuccess(parseResult.GatewayTransactionId, parseResult.TransactionTime);

            if (!isLateOrExtra)
            {
                order.MarkPaid(parseResult.TransactionTime);
            }
            else
            {
                _logger.LogWarning("Late or extra collection detected for OrderCode {OrderCode}, TxId {TxId}. Order status remains {Status}.",
                    order.OrderCode, tx.Id, order.Status);
            }

            existingWebhook.MarkProcessed();

            var userIdentity = order.AccountId.HasValue && _userIdentityPort is not null
                ? await _userIdentityPort.GetByAccountIdAsync(order.AccountId.Value, cancellationToken)
                : null;

            var invoice = await _invoiceRepository.GetByPaymentOrderIdAsync(order.Id, cancellationToken);
            if (invoice is null && canIssueMonthlyPassInvoice)
            {
                invoice = MonthlyPassInvoice.FromSettlement(order, tx, parseResult.TransactionTime, userIdentity?.FullName);
                await _invoiceRepository.AddAsync(invoice, cancellationToken);
            }
            else if (invoice != null && !isLateOrExtra)
            {
                if (string.IsNullOrWhiteSpace(invoice.PricingSnapshot.DisplayName) &&
                    !string.IsNullOrWhiteSpace(userIdentity?.FullName))
                {
                    invoice.PricingSnapshot.DisplayName = userIdentity.FullName;
                }
                invoice.PricingSnapshot.Status = "PAID";
                invoice.PricingSnapshot.IsSettled = true;
                invoice.PricingSnapshot.PaidAt = parseResult.TransactionTime;
                invoice.PricingSnapshot.PaymentMethod = "PAYOS";
                invoice.PricingSnapshot.TransactionReference = tx.Id.ToString();
                invoice.PricingSnapshot.GatewayTransactionId = parseResult.GatewayTransactionId;
                _invoiceRepository.Update(invoice);
            }

            // Stage Outbox Event PaymentSucceededV1 BEFORE SaveChangesAsync to guarantee atomic commit!
            var outboxEvent = new PaymentSucceededV1
            {
                EventId = Guid.NewGuid(),
                OccurredAt = parseResult.TransactionTime,
                CorrelationId = order.OrderCode,
                PaymentOrderId = order.Id,
                PaymentTransactionId = tx.Id,
                PaymentMethod = "PAYOS",
                GatewayReference = parseResult.GatewayTransactionId,
                TenantId = order.TenantId,
                SiteId = order.SiteId,
                ReferenceType = order.ReferenceType.ToString(),
                ReferenceId = order.ReferenceId,
                PlateNumber = invoice?.PricingSnapshot.PlateNumber ?? order.PlateNumber,
                AccountId = order.AccountId,
                UserId = userIdentity?.UserId,
                Amount = parseResult.AmountVnd,
                ParkingFee = MonthlyPassInvoice.AppliesTo(order) ? order.FinalAmount : invoice?.BaseParkingFee ?? order.FinalAmount,
                PenaltyFee = invoice?.OverstayPenaltyFee,
                PenaltyReason = invoice?.PricingSnapshot.LineItems.FirstOrDefault(l => l.ItemType == "PENALTY_OVERSTAY")?.Description,
                Currency = invoice?.PricingSnapshot.Currency ?? "VND"
            };

            await _eventPublisher.PublishAsync(outboxEvent, cancellationToken);
            _logger.LogInformation("Legacy PaymentSucceededV1 staged. EventId {EventId}, PaymentOrderId {PaymentOrderId}, PaymentTransactionId {PaymentTransactionId}",
                outboxEvent.EventId, order.Id, tx.Id);

            // Atomic DB Commit: order + transaction + invoice + outboxMessage in one transaction
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Legacy PayOS transaction saved. OrderCode {OrderCode}, PaymentTransactionId {PaymentTransactionId}", order.OrderCode, tx.Id);
        }

        return new ProcessPayOsWebhookResult(true, "Webhook processed successfully.");
    }
}
