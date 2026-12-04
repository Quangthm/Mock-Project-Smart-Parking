namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public interface IAppealPaymentClient
{
    Task<IReadOnlyList<SettledOrderForAppeal>> ListEligibleSettledOrdersAsync(Guid driverAccountId, CancellationToken ct = default);
    Task<AppealRefundCreationResult> RequestAppealRefundAsync(AppealRefundCreationRequest request, CancellationToken ct = default);
}
