using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Enums;

namespace SmartParking.PaymentService.Application.Usecase.PassPlans;

internal static class MonthlyPassInvoice
{
    public static bool AppliesTo(PaymentOrder order) =>
        order.ReferenceType == ReferenceType.MONTHLY_PASS && order.OrderType == OrderType.MONTHLY_PASS_FEE;

    public static bool CanIssue(PaymentOrder order, decimal verifiedAmount, DateTimeOffset paidAt, DateTimeOffset now) =>
        AppliesTo(order) && order.Status == PaymentOrderStatus.PENDING && order.FinalAmount == verifiedAmount &&
        order.ExpiresAt is { } expiresAt && paidAt < expiresAt && now < expiresAt;

    public static Invoice FromSettlement(
        PaymentOrder order, PaymentTransaction transaction, DateTimeOffset paidAt, string? customerName)
    {
        return new Invoice
        {
            Id = Guid.NewGuid(),
            TenantId = order.TenantId,
            PaymentOrderId = order.Id,
            SiteId = order.SiteId,
            ReferenceType = order.ReferenceType,
            ReferenceId = order.ReferenceId,
            InvoiceNumber = $"INV-M-{order.Id:N}",
            FinalAmount = order.FinalAmount,
            CreatedAt = paidAt,
            PricingSnapshot = new InvoicePricingSnapshot
            {
                OrderCode = order.OrderCode,
                AccountId = order.AccountId,
                CustomerType = "REGISTERED_DRIVER",
                DisplayName = customerName,
                VehicleType = string.Empty,
                PlateNumber = order.PlateNumber,
                EntryTime = paidAt,
                PricingCutoffAt = paidAt,
                Currency = "VND",
                FinalTotalAmount = order.FinalAmount,
                Status = "PAID",
                IsSettled = true,
                PaidAt = paidAt,
                PaymentMethod = transaction.PaymentMethod.ToString(),
                TransactionReference = transaction.Id.ToString(),
                GatewayTransactionId = transaction.GatewayTransactionId,
                LineItems =
                [
                    new InvoiceLineItem
                    {
                        ItemType = "MONTHLY_PASS_FEE",
                        Description = "Monthly parking pass",
                        Unit = "PASS",
                        UnitRate = order.FinalAmount,
                        Amount = order.FinalAmount
                    }
                ]
            }
        };
    }
}
