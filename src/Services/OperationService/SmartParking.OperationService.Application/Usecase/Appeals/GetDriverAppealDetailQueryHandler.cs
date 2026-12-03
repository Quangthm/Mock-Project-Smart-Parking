using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed class GetDriverAppealDetailQueryHandler(
    ICurrentActor actor,
    IFinancialAppealRepository appeals)
    : IRequestHandler<GetDriverAppealDetailQuery, FinancialAppealDto>
{
    public async Task<FinancialAppealDto> Handle(GetDriverAppealDetailQuery query, CancellationToken ct)
    {
        var (_, accountId) = AdmissionActor.RequireDriver(actor);
        var appeal = await appeals.GetByIdForDriverAsync(query.AppealId, accountId, ct)
            ?? throw new ReservationGateException(404, "APPEAL_NOT_FOUND", "Financial appeal was not found.");
        var history = await appeals.ListHistoryAsync(appeal.Id, ct);
        return FinancialAppealMapper.ToDto(appeal, history);
    }
}
