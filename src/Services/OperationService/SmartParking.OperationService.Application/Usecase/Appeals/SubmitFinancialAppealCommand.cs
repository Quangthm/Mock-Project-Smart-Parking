using MediatR;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record SubmitFinancialAppealCommand(
    string? IdempotencyKey,
    SubmitFinancialAppealRequest Request) : IRequest<FinancialAppealDto>;
