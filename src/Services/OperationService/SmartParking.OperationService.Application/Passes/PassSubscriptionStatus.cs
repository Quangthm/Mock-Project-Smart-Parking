namespace SmartParking.OperationService.Application.Passes;

public sealed record PassSubscriptionStatus(
    Guid RequestId,
    string State,
    string? Code,
    Guid? PaymentOrderId,
    DateTimeOffset? PaymentExpiresAt,
    DateTimeOffset? ActiveAt,
    DateTimeOffset? ExpireAt);
