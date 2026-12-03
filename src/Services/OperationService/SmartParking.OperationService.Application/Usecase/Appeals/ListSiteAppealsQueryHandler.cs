using MediatR;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed class ListSiteAppealsQueryHandler(
    ISiteAppealAuthorizer authorizer,
    IFinancialAppealRepository appeals)
    : IRequestHandler<ListSiteAppealsQuery, IReadOnlyList<FinancialAppealDto>>
{
    public async Task<IReadOnlyList<FinancialAppealDto>> Handle(ListSiteAppealsQuery query, CancellationToken ct)
    {
        var scope = await authorizer.RequireSiteAppealReviewerAsync(query.SiteId, ct);
        var items = await appeals.ListBySiteAsync(scope.TenantId, scope.SiteId, query.Status, ct);
        return items.Select(a => FinancialAppealMapper.ToDto(a)).ToArray();
    }
}
