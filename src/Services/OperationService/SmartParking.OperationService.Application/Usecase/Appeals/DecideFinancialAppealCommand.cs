using MediatR;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record DecideFinancialAppealCommand(
    Guid SiteId,
    Guid AppealId,
    DecideFinancialAppealRequest Request) : IRequest<FinancialAppealDto>;
