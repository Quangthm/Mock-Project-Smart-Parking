using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed class EscalateAppealToOwnerCommandHandler(
    ISiteAppealAuthorizer authorizer,
    IFinancialAppealRepository appeals,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    TimeProvider clock)
    : IRequestHandler<EscalateAppealToOwnerCommand, FinancialAppealDto>
{
    public async Task<FinancialAppealDto> Handle(EscalateAppealToOwnerCommand command, CancellationToken ct)
    {
        var scope = await authorizer.RequireSiteAppealReviewerAsync(command.SiteId, command.AppealId, ct);
        var appeal = await appeals.GetByIdAsync(command.AppealId, ct);
        if (appeal is null || appeal.SiteId != scope.SiteId || appeal.TenantId != scope.TenantId)
            throw new ReservationGateException(404, "APPEAL_NOT_FOUND", "Financial appeal was not found for this site.");

        var now = clock.GetUtcNow();
        await using (var transaction = appeal.TargetType == FinancialAppeal.TargetIssuedUnpaidFine
            ? await work.BeginTransactionAsync(ct) : null)
        {
            if (transaction is not null)
            {
                await guards.LockSiteAsync(scope.SiteId, ct);
                appeal = await appeals.GetCurrentAsync(command.AppealId, ct);
                if (appeal is null || appeal.SiteId != scope.SiteId || appeal.TenantId != scope.TenantId)
                    throw new ReservationGateException(404, "APPEAL_NOT_FOUND", "Financial appeal was not found for this site.");
            }
            if (appeal.Status is not (FinancialAppeal.StatusSubmitted or FinancialAppeal.StatusInReview))
                throw new ReservationGateException(409, "INVALID_APPEAL_TRANSITION", "Only active appeals can be escalated to the Owner.");

            var previous = appeal.Status;
            appeal.EscalateToOwner(now);
            var entry = FinancialAppealHistory.Record(appeal.Id, scope.UserId, scope.Role, previous, appeal.Status, "ESCALATED_TO_OWNER", command.Note, now);
            await appeals.AddHistoryAsync(entry, ct);
            await work.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
        }

        var history = await appeals.ListHistoryAsync(appeal.Id, ct);
        return FinancialAppealMapper.ToDto(appeal, history);
    }
}
