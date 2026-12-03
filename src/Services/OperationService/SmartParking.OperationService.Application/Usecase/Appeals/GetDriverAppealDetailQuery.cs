using MediatR;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record GetDriverAppealDetailQuery(Guid AppealId) : IRequest<FinancialAppealDto>;
