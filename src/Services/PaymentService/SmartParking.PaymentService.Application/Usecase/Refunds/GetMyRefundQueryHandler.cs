using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.DTOs.Refunds;
using SmartParking.PaymentService.Domain.Exceptions;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed class GetMyRefundQueryHandler(IRefundRequestRepository refunds)
    : IRequestHandler<GetMyRefundQuery, RefundRequestDto>
{
    public async Task<RefundRequestDto> Handle(GetMyRefundQuery query, CancellationToken ct)
    {
        var refund = await refunds.GetByIdAsync(query.RefundId, ct)
            ?? throw new PaymentDomainException("REFUND_NOT_FOUND", $"Refund '{query.RefundId}' not found.");

        if (refund.PaymentOrder is null || refund.PaymentOrder.AccountId != query.AccountId)
            throw new PaymentDomainException("FORBIDDEN_ORDER_ACCESS", "You do not have permission to view this refund.");

        return RefundMapper.ToDto(refund);
    }
}
