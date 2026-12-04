using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using UserService.API.Hubs;
using UserService.Application.Common.Interfaces.Services;

namespace SmartParking.UserService.Tests;

public sealed class SignalRAccessRevocationNotifierTests
{
    [Fact]
    public async Task UserScopedRevocationsReachOnlyTheUserGroup()
    {
        var hub = new RecordingHubContext();
        var notifier = new SignalRAccessRevocationNotifier(hub,
            NullLogger<SignalRAccessRevocationNotifier>.Instance);
        var userId = Guid.NewGuid();
        var occurredAt = new DateTimeOffset(2025, 5, 1, 12, 0, 0, TimeSpan.Zero);

        await notifier.NotifyAsync(
            new AccessRevocationNotification(userId, null, "USER", "USER_LOCKED", occurredAt), default);
        await notifier.NotifyAsync(
            new AccessRevocationNotification(userId, null, "USER", "USER_DISABLED", occurredAt), default);

        Assert.Equal(2, hub.Sent.Count);
        Assert.All(hub.Sent, send => Assert.Equal(UserAccessHubGroups.ForUser(userId), send.Group));
        Assert.All(hub.Sent, send => Assert.Equal("AccessRevoked", send.Method));
        Assert.Contains("\"reasonCode\":\"USER_LOCKED\"", hub.Sent[0].Payload);
        Assert.Contains("\"scope\":\"USER\"", hub.Sent[0].Payload);
        Assert.Contains("\"reasonCode\":\"USER_DISABLED\"", hub.Sent[1].Payload);
    }

    [Fact]
    public async Task AccountScopedRevocationReachesOnlyThatAccountGroup()
    {
        var hub = new RecordingHubContext();
        var notifier = new SignalRAccessRevocationNotifier(hub,
            NullLogger<SignalRAccessRevocationNotifier>.Instance);
        var userId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var otherAccountId = Guid.NewGuid();
        var occurredAt = DateTimeOffset.UtcNow;

        await notifier.NotifyAsync(
            new AccessRevocationNotification(userId, accountId, "ACCOUNT", "ACCOUNT_DISABLED", occurredAt),
            default);

        var send = Assert.Single(hub.Sent);
        Assert.Equal(UserAccessHubGroups.ForAccount(accountId), send.Group);
        Assert.Equal("AccessRevoked", send.Method);
        Assert.Contains("\"reasonCode\":\"ACCOUNT_DISABLED\"", send.Payload);
        Assert.Contains("\"scope\":\"ACCOUNT\"", send.Payload);
        Assert.DoesNotContain(hub.Sent, s => s.Group == UserAccessHubGroups.ForUser(userId));
        Assert.DoesNotContain(hub.Sent, s => s.Group == UserAccessHubGroups.ForAccount(otherAccountId));
    }

    [Fact]
    public async Task UnsupportedScopeSendsNothing()
    {
        var hub = new RecordingHubContext();
        var notifier = new SignalRAccessRevocationNotifier(hub,
            NullLogger<SignalRAccessRevocationNotifier>.Instance);

        await notifier.NotifyAsync(
            new AccessRevocationNotification(Guid.NewGuid(), null, "TENANT", "TENANT_DISABLED",
                DateTimeOffset.UtcNow), default);

        Assert.Empty(hub.Sent);
    }

    private sealed record Send(string Group, string Method, string Payload);

    private sealed class RecordingHubContext : IHubContext<UserAccessHub>
    {
        public RecordingHubClients Recorded { get; } = new();
        public List<Send> Sent => Recorded.Sent;
        public IHubClients Clients => Recorded;
        public IGroupManager Groups { get; } = new NullGroups();
    }

    private sealed class RecordingHubClients : IHubClients
    {
        private readonly Dictionary<string, RecordingClientProxy> proxies = [];

        public List<Send> Sent { get; } = [];

        public IClientProxy Group(string groupName)
        {
            if (!proxies.TryGetValue(groupName, out var proxy))
            {
                proxy = new RecordingClientProxy((method, args) =>
                    Sent.Add(new Send(groupName, method, JsonSerializer.Serialize(args[0]))));
                proxies[groupName] = proxy;
            }

            return proxy;
        }

        public IClientProxy All => throw new NotSupportedException();

        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) =>
            throw new NotSupportedException();

        public IClientProxy Client(string connectionId) => throw new NotSupportedException();

        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();

        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) =>
            throw new NotSupportedException();

        public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();

        public IClientProxy User(string userId) => throw new NotSupportedException();

        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();
    }

    private sealed class RecordingClientProxy(Action<string, object?[]> onSend) : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args,
            CancellationToken cancellationToken = default)
        {
            onSend(method, args);
            return Task.CompletedTask;
        }
    }

    private sealed class NullGroups : IGroupManager
    {
        public Task AddToGroupAsync(string connectionId, string groupName,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RemoveFromGroupAsync(string connectionId, string groupName,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}