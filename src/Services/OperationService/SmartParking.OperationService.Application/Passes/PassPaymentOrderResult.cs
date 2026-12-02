namespace SmartParking.OperationService.Application.Passes;

public sealed record PassPaymentOrderResult(Guid OrderId, decimal Amount, string Status, DateTimeOffset ExpiresAt);
