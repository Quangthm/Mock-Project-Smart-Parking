namespace SmartParking.OperationService.Application.Passes;

public sealed record PreparePassPurchaseResult(
    Guid RequestId,
    string State,
    Guid? PaymentOrderId,
    string? Code,
    DateTimeOffset? PaymentExpiresAt,
    PassPlanSnapshot PlanSnapshot,
    PassFinancialTermsSnapshot FinancialTermsSnapshot);
