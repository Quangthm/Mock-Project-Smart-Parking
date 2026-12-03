using MediatR;
using SmartParking.PaymentService.Application.DTOs.Refunds;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed record CreateAppealRefundCommand(CreateAppealRefundRequestDto Request)
    : IRequest<AppealRefundResultDto>;
