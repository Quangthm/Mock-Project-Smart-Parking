namespace SmartParking.OperationService.Application.Passes;

public interface IPassLatePaymentReconciler
{
    Task RequestRefundAsync(PassLatePayment payment, CancellationToken ct);
}
