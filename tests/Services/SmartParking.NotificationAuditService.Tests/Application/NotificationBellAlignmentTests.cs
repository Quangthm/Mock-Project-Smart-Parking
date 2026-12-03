using Microsoft.Extensions.Logging.Abstractions;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Application.Usecase.Notifications.Commands.ProcessPaymentNotification;
using SmartParking.NotificationAuditService.Application.Usecase.Notifications.Commands.ProcessReservationNotification;
using SmartParking.NotificationAuditService.Application.Usecase.Notifications.Queries.GetDriverNotifications;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Domain.Enums;
using SmartParking.NotificationAuditService.Tests.TestDoubles;

namespace SmartParking.NotificationAuditService.Tests.Application;

public sealed class NotificationBellAlignmentTests
{
    private sealed class StubUserIdentityLookupPort(Dictionary<Guid, UserIdentityInfo> map) : IUserIdentityLookupPort
    {
        public Task<UserIdentityInfo?> GetByAccountIdAsync(Guid accountId, CancellationToken cancellationToken = default) =>
            Task.FromResult(map.TryGetValue(accountId, out var info) ? info : null);
    }

    [Fact]
    public async Task ProcessReservation_WhenEventHasAccountIdOnly_ResolvesUserIdFromPort()
    {
        var accountId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var notificationRepo = new FakeNotificationRepository();
        var dispatcher = new FakeNotificationDispatcher();
        var uow = new FakeUnitOfWork();
        var userLookup = new StubUserIdentityLookupPort(new()
        {
            [accountId] = new(accountId, userId, "Phạm Minh Đức", "DRIVER")
        });

        var handler = new ProcessReservationNotificationCommandHandler(
            notificationRepo,
            dispatcher,
            uow,
            NullLogger<ProcessReservationNotificationCommandHandler>.Instance,
            userLookup);

        var eventId = Guid.NewGuid();
        var result = await handler.Handle(new ProcessReservationNotificationCommand
        {
            EventId = eventId,
            ReservationId = Guid.NewGuid(),
            AccountId = accountId,
            UserId = null,
            SiteId = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UtcNow
        }, CancellationToken.None);

        Assert.True(result.Success);
        var saved = Assert.Single(notificationRepo.Notifications);
        Assert.Equal(userId, saved.RecipientId);
        Assert.Equal($"RES_{eventId}_{userId}", saved.IdempotencyKey);
        Assert.Equal("Đặt chỗ đỗ xe thành công", saved.Title);
    }

    [Fact]
    public async Task ProcessPayment_WhenLookupPortConfiguredAndUserIdMissingAndUnresolvable_ThrowsForRetry()
    {
        var accountId = Guid.NewGuid();
        var handler = new ProcessPaymentNotificationCommandHandler(
            new FakeNotificationRepository(),
            new FakeCentralAuditProjectionRepository(),
            new FakeNotificationDispatcher(),
            new FakeUnitOfWork(),
            NullLogger<ProcessPaymentNotificationCommandHandler>.Instance,
            new StubUserIdentityLookupPort(new()));

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new ProcessPaymentNotificationCommand
        {
            EventId = Guid.NewGuid(),
            PaymentOrderId = Guid.NewGuid(),
            PaymentTransactionId = Guid.NewGuid(),
            PaymentMethod = "PAYOS",
            AccountId = accountId,
            UserId = null,
            Amount = 20_000m,
            ParkingFee = 20_000m,
            Currency = "VND"
        }, CancellationToken.None));
    }

    [Fact]
    public async Task GetDriverNotifications_FiltersOnlyInAppChannel()
    {
        var userId = Guid.NewGuid();
        var repo = new FakeNotificationRepository();
        await repo.AddAsync(DurableNotification.Create(
            "PaymentSucceededV1", "k-inapp", userId, NotificationChannel.IN_APP, "PAYMENT_SUCCESS", "{}", title: "InApp", message: "Bell"));
        await repo.AddAsync(DurableNotification.Create(
            "PaymentSucceededV1", "k-email", userId, NotificationChannel.EMAIL, "PAYMENT_SUCCESS_EMAIL", "{}", title: "Email", message: "Mail"));

        var handler = new GetDriverNotificationsQueryHandler(repo, NullLogger<GetDriverNotificationsQueryHandler>.Instance);
        var items = await handler.Handle(new GetDriverNotificationsQuery
        {
            RecipientId = userId,
            Limit = 50
        }, CancellationToken.None);

        var single = Assert.Single(items);
        Assert.Equal("IN_APP", single.Channel);
        Assert.Equal("InApp", single.Title);
    }
}
