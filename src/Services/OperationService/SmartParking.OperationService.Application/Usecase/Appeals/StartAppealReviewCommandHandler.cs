using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed class StartAppealReviewCommandHandler(
    ISiteAppealAuthorizer authorizer,
    IFinancialAppealRepository appeals,
    IAppealNotificationPublisher notifier,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    TimeProvider clock)
    : IRequestHandler<StartAppealReviewCommand, FinancialAppealDto>
{
    public async Task<FinancialAppealDto> Handle(StartAppealReviewCommand command, CancellationToken ct)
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
            var previous = appeal.Status;
            if (previous != FinancialAppeal.StatusSubmitted)
                throw new ReservationGateException(409, "INVALID_APPEAL_TRANSITION", $"Appeal in state '{previous}' cannot be moved to IN_REVIEW.");

            appeal.StartReview(scope.UserId, now);
            var entry = FinancialAppealHistory.Record(appeal.Id, scope.UserId, scope.Role, previous, appeal.Status, "REVIEW_STARTED", null, now);
            await appeals.AddHistoryAsync(entry, ct);
            await work.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
        }

        await notifier.PublishStatusChangedAsync(
            appeal.Id, appeal.AppealNumber, appeal.TenantId, appeal.SiteId, appeal.DriverAccountId,
            appeal.Status, appeal.ResolutionMode, appeal.ApprovedAdjustmentAmount,
            appeal.RefundRequestId, appeal.RefundStatusSnapshot, null, now, ct);

        var history = await appeals.ListHistoryAsync(appeal.Id, ct);
        return FinancialAppealMapper.ToDto(appeal, history);
    }
}
