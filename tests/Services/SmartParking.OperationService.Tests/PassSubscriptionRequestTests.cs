using SmartParking.OperationService.Domain.PassPlans;

namespace SmartParking.OperationService.Tests;

public sealed class PassSubscriptionRequestTests
{
    [Fact]
    public void Allowed_request_cannot_activate_when_payment_time_reaches_hold_deadline()
    {
        var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var request = CreateRequest(now);
        var receivedAt = now.AddSeconds(1);
        Assert.True(request.AcceptDecision(request.AttemptId, request.AttemptNumber, Guid.NewGuid(),
            receivedAt, true, receivedAt));
        var expiresAt = receivedAt.AddMinutes(15);
        request.RecordPaymentOrder(Guid.NewGuid(), expiresAt);

        Assert.False(request.Activate(Guid.NewGuid(), Guid.NewGuid(), expiresAt, expiresAt.AddMonths(1), expiresAt));
        Assert.Equal("PENDING_PAYMENT", request.State);
    }

    [Fact]
    public void Allowed_request_activates_only_before_hold_deadline()
    {
        var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var request = CreateRequest(now);
        var receivedAt = now.AddSeconds(1);
        Assert.True(request.AcceptDecision(request.AttemptId, request.AttemptNumber, Guid.NewGuid(),
            receivedAt, true, receivedAt));
        var expiresAt = receivedAt.AddMinutes(15);
        request.RecordPaymentOrder(Guid.NewGuid(), expiresAt);

        Assert.True(request.Activate(Guid.NewGuid(), Guid.NewGuid(), expiresAt.AddSeconds(-1),
            expiresAt.AddMonths(1), expiresAt.AddSeconds(-1)));
        Assert.Equal("ACTIVE", request.State);
    }

    [Fact]
    public void Expired_order_is_terminal_until_a_late_paid_event_records_refund()
    {
        var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var request = CreateRequest(now);
        var receivedAt = now.AddSeconds(1);
        Assert.True(request.AcceptDecision(request.AttemptId, request.AttemptNumber, Guid.NewGuid(),
            receivedAt, true, receivedAt));
        var expiresAt = receivedAt.AddMinutes(15);
        request.RecordPaymentOrder(Guid.NewGuid(), expiresAt);

        Assert.True(request.ExpirePaymentOrder(expiresAt));
        Assert.Equal("EXPIRED", request.State);
        Assert.True(request.RecordLatePaymentReconciliation(Guid.NewGuid(), Guid.NewGuid()));
        Assert.Equal("REFUND_REQUESTED", request.State);
    }

    private static PassSubscriptionRequest CreateRequest(DateTimeOffset now) => PassSubscriptionRequest.Admit(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "fingerprint",
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "51A12345", "CAR", Guid.NewGuid(), 1,
        Guid.NewGuid(), 1, 100_000, "VND", 15, "{}", "{}", now);
}
