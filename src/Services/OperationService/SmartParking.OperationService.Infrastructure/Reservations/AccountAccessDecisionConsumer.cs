using MassTransit;
using MediatR;
using SmartParking.Contracts.AccountAccess;
using SmartParking.OperationService.Application.Passes;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Infrastructure.Reservations;

public sealed class AccountAccessDecisionConsumer(
    IReservationRequestRepository requests,
    IMediator mediator) : IConsumer<AccountAccessDecisionV1>
{
    public async Task Consume(ConsumeContext<AccountAccessDecisionV1> context)
    {
        var decision = context.Message;
        if (context.CorrelationId != decision.WorkflowId || context.MessageId != decision.AttemptId)
            throw new ArgumentException("Invalid Account decision envelope.");

        var reservation = await requests.FindForWorkerAsync(decision.WorkflowId, context.CancellationToken);
        if (reservation?.AccountCheck is not null)
        {
            var saga = await context.GetSendEndpoint(new Uri($"queue:{AdmissionMessages.SagaQueue}"));
            await saga.Send(decision, send => send.CorrelationId = decision.WorkflowId, context.CancellationToken);
            return;
        }

        await mediator.Send(new RecordPassSubscriptionAccessDecisionCommand(decision), context.CancellationToken);
    }
}
