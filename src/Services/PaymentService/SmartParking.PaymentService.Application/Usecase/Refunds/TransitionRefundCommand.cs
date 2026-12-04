using MediatR;
using SmartParking.PaymentService.Application.DTOs.Refunds;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed record TransitionRefundCommand(
    Guid RefundId,
    Guid ActorId,
    bool IsOwner,
    string Status,
    bool HandledByOwner) : IRequest<RefundRequestDto>;
