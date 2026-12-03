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
        var scopes = await authorizer.ListAppealReviewerScopesAsync(query.SiteId, ct);
        var items = new List<FinancialAppealDto>();
        foreach (var scope in scopes)
        {
            var records = await appeals.ListBySiteAsync(scope.TenantId, scope.SiteId, query.Status, ct);
            items.AddRange(records.Select(a => FinancialAppealMapper.ToDto(a)));
        }
        return items.OrderByDescending(item => item.CreatedAt).ToArray();
    }
}
