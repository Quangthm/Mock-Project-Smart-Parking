namespace SmartParking.PaymentService.Application.DTOs.PassPlans;

public sealed record ReconcileLateMonthlyPassPaymentResult(
    Guid RefundRequestId,
    Guid PaymentTransactionId,
    decimal Amount,
    string Status);
