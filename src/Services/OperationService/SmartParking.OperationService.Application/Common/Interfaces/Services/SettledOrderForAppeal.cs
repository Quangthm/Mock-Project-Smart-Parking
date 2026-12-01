namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public sealed record SettledOrderForAppeal(
    Guid OrderId,
    Guid TenantId,
    Guid SiteId,
    Guid SessionId,
    Guid CollectionId,
    decimal BaseParkingFee,
    decimal PenaltyFee,
    decimal PaidAmount,
    decimal RemainingRefundableAmount,
    string Currency,
    DateTimeOffset PaidAt,
    string OrderStatus);
