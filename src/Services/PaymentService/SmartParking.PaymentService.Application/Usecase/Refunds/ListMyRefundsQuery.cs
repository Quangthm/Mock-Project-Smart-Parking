using MediatR;
using SmartParking.PaymentService.Application.DTOs.Refunds;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed record ListMyRefundsQuery(Guid AccountId, Guid? OrderId = null) : IRequest<IReadOnlyList<RefundRequestDto>>;
