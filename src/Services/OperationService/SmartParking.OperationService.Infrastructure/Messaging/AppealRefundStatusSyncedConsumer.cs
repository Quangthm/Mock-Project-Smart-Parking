using MassTransit;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;

namespace SmartParking.OperationService.Infrastructure.Messaging;

public sealed class AppealRefundStatusSyncedConsumer(
    IFinancialAppealRepository appeals,
    IUnitOfWork work) : IConsumer<RefundStatusChangedV1>
{
    public async Task Consume(ConsumeContext<RefundStatusChangedV1> context)
    {
        var msg = context.Message;
        if (!string.Equals(msg.SourceReferenceType, "FINANCIAL_APPEAL", StringComparison.OrdinalIgnoreCase)
            || msg.SourceReferenceId is not { } appealId
            || appealId == Guid.Empty)
        {
            return;
        }

        var appeal = await appeals.GetByIdAsync(appealId, context.CancellationToken);
        if (appeal is null)
            return;

        appeal.AttachRefundOutcome(msg.RefundRequestId, msg.Status, msg.OccurredAt);
        await work.SaveChangesAsync(context.CancellationToken);
    }
}
