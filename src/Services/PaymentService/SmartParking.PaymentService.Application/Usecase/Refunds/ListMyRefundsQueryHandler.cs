using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.DTOs.Refunds;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed class ListMyRefundsQueryHandler(IRefundRequestRepository refunds)
    : IRequestHandler<ListMyRefundsQuery, IReadOnlyList<RefundRequestDto>>
{
    public async Task<IReadOnlyList<RefundRequestDto>> Handle(ListMyRefundsQuery query, CancellationToken ct)
    {
        var list = await refunds.ListByAccountAsync(query.AccountId, query.OrderId, ct);
        return list.Select(RefundMapper.ToDto).ToArray();
    }
}
