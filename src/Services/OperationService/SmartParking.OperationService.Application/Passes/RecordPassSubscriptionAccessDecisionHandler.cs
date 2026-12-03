using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Domain.PassPlans;

namespace SmartParking.OperationService.Application.Passes;

public sealed class RecordPassSubscriptionAccessDecisionHandler(
    IPassSubscriptionRequestRepository requests,
    IUnitOfWork work,
    TimeProvider clock) : IRequestHandler<RecordPassSubscriptionAccessDecisionCommand>
{
    public async Task Handle(RecordPassSubscriptionAccessDecisionCommand command, CancellationToken ct)
    {
        var decision = command.Decision;
        if (decision.Operation != "SUBSCRIBE_MONTHLY_PASS" || decision.Role != "driver") return;
        await using var transaction = await work.BeginTransactionAsync(ct);
        var request = await requests.LockAsync(decision.WorkflowId, ct);
        if (request is null || request.UserId != decision.UserId || request.AccountId != decision.AccountId) return;
        request.AcceptDecision(decision.AttemptId, decision.AttemptNumber, decision.DecisionId,
            decision.DecidedAt, decision.Allowed, clock.GetUtcNow());
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
