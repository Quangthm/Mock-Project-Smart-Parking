using MediatR;
using SmartParking.PaymentService.Application.DTOs.Refunds;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed record GetMyRefundQuery(Guid AccountId, Guid RefundId) : IRequest<RefundRequestDto>;
