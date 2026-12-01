using MediatR;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record ListSiteAppealsQuery(Guid SiteId, string? Status = null) : IRequest<IReadOnlyList<FinancialAppealDto>>;
