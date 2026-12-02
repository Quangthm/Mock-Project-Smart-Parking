using MassTransit;
using MediatR;
using SmartParking.OperationService.Application.Passes;

namespace SmartParking.OperationService.Infrastructure.Messaging;

public sealed class PassSubscriptionPaymentSucceededConsumer(IMediator mediator) : IConsumer<PaymentSucceededV1>
{
    public Task Consume(ConsumeContext<PaymentSucceededV1> context)
    {
        var payment = context.Message;
        if (!string.Equals(payment.ReferenceType, "MONTHLY_PASS", StringComparison.OrdinalIgnoreCase))
            return Task.CompletedTask;
        return mediator.Send(new RecordPassSubscriptionPaymentCommand(
            payment.EventId, payment.PaymentOrderId, payment.PaymentTransactionId,
            payment.TenantId, payment.SiteId, payment.AccountId, payment.ReferenceId,
            payment.ReferenceType, payment.PlateNumber, payment.Amount, payment.Currency,
            payment.OccurredAt), context.CancellationToken);
    }
}
