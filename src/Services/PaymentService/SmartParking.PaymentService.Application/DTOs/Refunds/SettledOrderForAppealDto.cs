namespace SmartParking.PaymentService.Application.DTOs.Refunds;

public sealed record SettledOrderForAppealDto(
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
