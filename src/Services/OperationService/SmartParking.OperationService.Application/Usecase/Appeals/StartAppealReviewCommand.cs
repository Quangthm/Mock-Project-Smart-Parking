using MediatR;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record StartAppealReviewCommand(Guid SiteId, Guid AppealId) : IRequest<FinancialAppealDto>;
