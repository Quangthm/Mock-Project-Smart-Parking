using MediatR;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record ListDriverAppealsQuery : IRequest<IReadOnlyList<FinancialAppealDto>>;
