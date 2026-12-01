using MassTransit;
using MediatR;
using SmartParking.Contracts.AccountAccess;
using SmartParking.OperationService.Application.Passes;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Infrastructure.Reservations;

public sealed class AccountAccessDecisionConsumer(IMediator mediator) : IConsumer<AccountAccessDecisionV1>
{
    public async Task Consume(ConsumeContext<AccountAccessDecisionV1> context)
    {
        await mediator.Send(new RecordAccountAccessDecisionCommand(context.Message), context.CancellationToken);
        await mediator.Send(new RecordPassSubscriptionAccessDecisionCommand(context.Message), context.CancellationToken);
    }
}
