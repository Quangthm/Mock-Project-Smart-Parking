using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed class ListDriverAppealsQueryHandler(
    ICurrentActor actor,
    IFinancialAppealRepository appeals)
    : IRequestHandler<ListDriverAppealsQuery, IReadOnlyList<FinancialAppealDto>>
{
    public async Task<IReadOnlyList<FinancialAppealDto>> Handle(ListDriverAppealsQuery query, CancellationToken ct)
    {
        var (_, accountId) = AdmissionActor.RequireDriver(actor);
        var items = await appeals.ListByDriverAsync(accountId, ct);
        return items.Select(a => FinancialAppealMapper.ToDto(a)).ToArray();
    }
}
