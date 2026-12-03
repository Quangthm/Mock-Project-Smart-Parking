using MassTransit;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Infrastructure.Reservations;

public sealed class CancellationFinalizationConsumer : IConsumer<FinalizeCancellationCommand>
{
    public async Task Consume(ConsumeContext<FinalizeCancellationCommand> context)
    {
        var id = context.Message.RequestId;
        if (id == Guid.Empty || context.CorrelationId != id)
            throw new ArgumentException("Invalid cancellation finalization correlation.");

        var saga = await context.GetSendEndpoint(new Uri($"queue:{CancellationMessages.SagaQueue}"));
        await saga.Send(context.Message, send => send.CorrelationId = id, context.CancellationToken);
    }
}
