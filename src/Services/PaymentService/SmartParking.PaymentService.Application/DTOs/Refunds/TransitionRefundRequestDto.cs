namespace SmartParking.PaymentService.Application.DTOs.Refunds;

public sealed record TransitionRefundRequestDto(
    string Status,
    bool HandledByOwner = false);
