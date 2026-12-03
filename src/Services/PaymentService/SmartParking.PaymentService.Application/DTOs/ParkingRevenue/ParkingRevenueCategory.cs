namespace SmartParking.PaymentService.Application.DTOs.ParkingRevenue;

public sealed record ParkingRevenueCategory(
    string Category,
    decimal CollectedAmount,
    decimal SettledAmount,
    decimal PendingRefundAmount,
    decimal RefundedAmount);
