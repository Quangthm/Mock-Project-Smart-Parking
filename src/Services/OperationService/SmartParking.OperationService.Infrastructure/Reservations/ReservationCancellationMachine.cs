using MassTransit;
using MediatR;
using SmartParking.Contracts.AccountAccess;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Persistence.Entities;

namespace SmartParking.OperationService.Infrastructure.Reservations;

public sealed class ReservationCancellationMachine : MassTransitStateMachine<ReservationCancellationState>
{
    public State Checking { get; private set; } = null!;
    public State Finalizing { get; private set; } = null!;
    public Event<StartCancellationAdmission> Started { get; private set; } = null!;
    public Event<CheckCancellationDeadline> Deadline { get; private set; } = null!;
    public Event<AccountAccessDecisionV1> Account { get; private set; } = null!;
    public Event<FinalizeCancellationCommand> FinalizeRequested { get; private set; } = null!;

    public ReservationCancellationMachine()
    {
        InstanceState(x => x.CurrentState);
        Event(() => Started, x => x.CorrelateById(c => c.Message.RequestId));
        Event(() => Deadline, x => x.CorrelateById(c => c.Message.RequestId));
        Event(() => Account, x => x.CorrelateById(c => c.Message.WorkflowId));
        Event(() => FinalizeRequested, x => x.CorrelateById(c => c.Message.RequestId));

        Initially(Apply(When(Started)).IfElse(c => c.Saga.Outcome == "CHECKING",
            next => next.TransitionTo(Checking), next => next.Finalize()));

        During(Checking,
            Ignore(Started),
            Ignore(FinalizeRequested),
            Branch(Account),
            Branch(Deadline));

        During(Finalizing,
            Ignore(Started),
            Ignore(Account),
            Apply(When(FinalizeRequested)).If(c => c.Saga.Outcome != "FINALIZING", next => next.Finalize()),
            Apply(When(Deadline)).If(c => c.Saga.Outcome != "FINALIZING", next => next.Finalize()));

        During(Final,
            Ignore(Started),
            Ignore(Account),
            Ignore(FinalizeRequested),
            Ignore(Deadline));
    }

    private EventActivityBinder<ReservationCancellationState, T> Branch<T>(Event<T> signal) where T : class =>
        Apply(When(signal))
            .If(c => c.Saga.Outcome == "FINALIZING", next => next.TransitionTo(Finalizing))
            .If(c => c.Saga.Outcome is not ("CHECKING" or "FINALIZING"), next => next.Finalize());

    private static EventActivityBinder<ReservationCancellationState, T> Apply<T>(
        EventActivityBinder<ReservationCancellationState, T> binder) where T : class =>
        binder.ThenAsync(async context =>
        {
            if (context.CorrelationId != context.Saga.CorrelationId)
                throw new ArgumentException("Cancellation message correlation mismatch.");
            var mediator = context.GetServiceOrCreateInstance<IMediator>();
            context.Saga.Outcome = await mediator.Send(
                new ProcessCancellationSignal(context.Saga.CorrelationId, context.Message),
                context.CancellationToken);
        });
}
