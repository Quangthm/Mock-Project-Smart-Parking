namespace SmartParking.OperationService.Application.Passes;

public interface IPassPaymentOrderOwner
{
    Task<PassPaymentOrderResult> CreateMonthlyPassOrderAsync(PassPaymentOrderRequest request, CancellationToken ct);
}
