using MediatR;
using SmartParking.PaymentService.Application.DTOs.Refunds;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed record GetEligibleSettledOrdersForAppealQuery(Guid DriverAccountId)
    : IRequest<IReadOnlyList<SettledOrderForAppealDto>>;
