using MassTransit;
using Microsoft.Extensions.Logging.Abstractions;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Domain.Enums;
using SmartParking.NotificationAuditService.Domain.Exceptions;
using SmartParking.NotificationAuditService.Infrastructure.Consumers;
using SmartParking.NotificationAuditService.Tests.TestDoubles;
using SmartParking.OperationService.Application.Contracts.Appeals;
using SmartParking.PaymentService.Domain.Events;
using Xunit;

namespace SmartParking.NotificationAuditService.Tests.Application;

public sealed class SupportTicketsAndAppealNotificationsTests
{
    [Fact]
    public async Task AC138_GeneralSupportTicket_AllowsCreationWithoutFinancialRef_AndScopesAccess()
    {
        var repo = new FakeSupportTicketRepository();
        var notificationRepo = new FakeNotificationRepository();
        var dispatcher = new FakeNotificationDispatcher();
        var uow = new FakeUnitOfWork();

        var driverId = Guid.NewGuid();
        var otherDriverId = Guid.NewGuid();
        var staffId = Guid.NewGuid();

        var createHandler = new CreateSupportTicketCommandHandler(repo, uow);
        var created = await createHandler.Handle(new CreateSupportTicketCommand(
            driverId,
            "driver",
            "ticket-key-1",
            new CreateSupportTicketRequestDto("GENERAL_INQUIRY", "Question about QR", "Can I scan twice if barrier stuck?")),
            CancellationToken.None);

        Assert.Equal(SupportTicket.StatusOpen, created.Status);
        Assert.False(created.GrantsRefundAuthority);
        Assert.Single(created.Messages!);

        // Idempotency replay returns same ticket without creating a second record
        var replay = await createHandler.Handle(new CreateSupportTicketCommand(
            driverId,
            "driver",
            "ticket-key-1",
            new CreateSupportTicketRequestDto("GENERAL_INQUIRY", "Question about QR", "Can I scan twice if barrier stuck?")),
            CancellationToken.None);
        Assert.Equal(created.TicketId, replay.TicketId);
        Assert.True(replay.IsReplayed);

        // Foreign Driver denied (NotificationForbiddenException -> 403)
        var detailHandler = new GetSupportTicketDetailQueryHandler(repo);
        await Assert.ThrowsAsync<NotificationForbiddenException>(() =>
            detailHandler.Handle(new GetSupportTicketDetailQuery(created.TicketId, otherDriverId, IsStaff: false), CancellationToken.None));

        // Staff updates status -> WAITING_FOR_CUSTOMER -> RESOLVED and notifies requester
        var statusHandler = new UpdateSupportTicketStatusCommandHandler(repo, notificationRepo, dispatcher, uow);
        var waiting = await statusHandler.Handle(
            new UpdateSupportTicketStatusCommand(created.TicketId, staffId, SupportTicket.StatusWaitingForCustomer, "Please attach photo"),
            CancellationToken.None);
        Assert.Equal(SupportTicket.StatusWaitingForCustomer, waiting.Status);

        var resolved = await statusHandler.Handle(
            new UpdateSupportTicketStatusCommand(created.TicketId, staffId, SupportTicket.StatusResolved, "Explained scanner retry"),
            CancellationToken.None);
        Assert.Equal(SupportTicket.StatusResolved, resolved.Status);
        Assert.Equal(2, notificationRepo.Notifications.Count);
        Assert.All(notificationRepo.Notifications, n => Assert.Equal(driverId, n.RecipientId));
    }

    [Fact]
    public async Task AppealAndRefundConsumers_ResolveUserIdFromAccountIdAndNotifyDriver()
    {
        var notifications = new FakeNotificationRepository();
        var dispatcher = new FakeNotificationDispatcher();
        var uow = new FakeUnitOfWork();

        var accountId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var lookup = new StubIdentityLookup(accountId, userId);

        var appealConsumer = new AppealStatusNotificationConsumer(
            notifications, dispatcher, lookup, uow, NullLogger<AppealStatusNotificationConsumer>.Instance);
        var refundConsumer = new RefundStatusNotificationConsumer(
            notifications, dispatcher, lookup, uow, NullLogger<RefundStatusNotificationConsumer>.Instance);

        var occurred = DateTimeOffset.UtcNow;
        var appealMsg = new AppealStatusChangedV1(
            Guid.NewGuid(), "APL-20261201-ABC123", Guid.NewGuid(), Guid.NewGuid(), accountId,
            "ACCEPTED", "SETTLED_REFUND_REQUESTED", 25000m, Guid.NewGuid(), "REFUND_REQUESTED", "Approved", occurred);

        await appealConsumer.Consume(new FakeConsumeContext<AppealStatusChangedV1>(appealMsg));
        var refundMsg = new RefundStatusChangedV1(
            appealMsg.RefundRequestId!.Value, appealMsg.TenantId, Guid.NewGuid(), "FINANCIAL_APPEAL", appealMsg.AppealId,
            "REFUND_COMPLETED", 25000m, accountId, occurred.AddMinutes(5));
        await refundConsumer.Consume(new FakeConsumeContext<RefundStatusChangedV1>(refundMsg));

        Assert.Equal(2, notifications.Notifications.Count);
        Assert.All(notifications.Notifications, n =>
        {
            Assert.Equal(userId, n.RecipientId);
            Assert.Equal(NotificationChannel.IN_APP, n.Channel);
        });
    }

    private sealed class FakeSupportTicketRepository : ISupportTicketRepository
    {
        public readonly List<SupportTicket> Tickets = [];
        public Task<SupportTicket?> GetByIdWithMessagesAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Tickets.FirstOrDefault(t => t.Id == id));
        public Task<SupportTicket?> FindByIdempotencyKeyAsync(Guid requesterId, string idempotencyKey, CancellationToken ct = default) =>
            Task.FromResult(Tickets.FirstOrDefault(t => t.RequesterId == requesterId && t.IdempotencyKey == idempotencyKey));
        public Task<IReadOnlyList<SupportTicket>> ListByRequesterAsync(Guid requesterId, string? status, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SupportTicket>>(Tickets.Where(t => t.RequesterId == requesterId).ToList());
        public Task<IReadOnlyList<SupportTicket>> ListForStaffAsync(string? status, string? category, Guid? siteId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SupportTicket>>(Tickets.ToList());
        public Task AddAsync(SupportTicket ticket, CancellationToken ct = default) { Tickets.Add(ticket); return Task.CompletedTask; }
        public Task AddMessageAsync(SupportTicketMessage message, CancellationToken ct = default)
        {
            var ticket = Tickets.First(t => t.Id == message.TicketId);
            ticket.Messages.Add(message);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task SupportTickets_ConflictExceptionsAndStaffScopeEnforcement()
    {
        var repo = new FakeSupportTicketRepository();
        var notificationRepo = new FakeNotificationRepository();
        var dispatcher = new FakeNotificationDispatcher();
        var uow = new FakeUnitOfWork();

        var driverId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var siteA = Guid.NewGuid();
        var siteB = Guid.NewGuid();

        var createHandler = new CreateSupportTicketCommandHandler(repo, uow);
        var ticketA = await createHandler.Handle(new CreateSupportTicketCommand(
            driverId,
            "driver",
            "ticket-conflict-k1",
            new CreateSupportTicketRequestDto("GENERAL_INQUIRY", "Site A question", "Gate A light blinking", "MEDIUM", siteA, tenantA)),
            CancellationToken.None);

        // Idempotency key reused with DIFFERENT payload throws 409 NotificationConflictException
        var mismatchEx = await Assert.ThrowsAsync<NotificationConflictException>(() =>
            createHandler.Handle(new CreateSupportTicketCommand(
                driverId,
                "driver",
                "ticket-conflict-k1",
                new CreateSupportTicketRequestDto("SYSTEM_BUG", "Completely different", "Different payload", "HIGH", siteB, tenantB)),
                CancellationToken.None));
        Assert.Equal("IDEMPOTENCY_PAYLOAD_MISMATCH", mismatchEx.Code);

        // Operator assigned only to siteB is forbidden from viewing or updating siteA ticket
        var opBScope = new StubStaffScopeResolver(new StaffSupportScope(false, false, new HashSet<Guid> { tenantB }, new HashSet<Guid> { siteB }));
        var staffDetail = new GetSupportTicketDetailQueryHandler(repo, opBScope);
        await Assert.ThrowsAsync<NotificationForbiddenException>(() =>
            staffDetail.Handle(new GetSupportTicketDetailQuery(ticketA.TicketId, Guid.NewGuid(), IsStaff: true), CancellationToken.None));

        var listHandler = new ListStaffSupportTicketsQueryHandler(repo, opBScope);
        var visibleForOpB = await listHandler.Handle(new ListStaffSupportTicketsQuery(), CancellationToken.None);
        Assert.Empty(visibleForOpB);

        // Operator assigned to siteA can close ticket, then invalid transition / posting to closed throws NotificationConflictException
        var opAScope = new StubStaffScopeResolver(new StaffSupportScope(false, false, new HashSet<Guid> { tenantA }, new HashSet<Guid> { siteA }));
        var statusHandler = new UpdateSupportTicketStatusCommandHandler(repo, notificationRepo, dispatcher, uow, opAScope);
        await statusHandler.Handle(new UpdateSupportTicketStatusCommand(ticketA.TicketId, Guid.NewGuid(), SupportTicket.StatusClosed, "Done"), CancellationToken.None);

        var invalidTransEx = await Assert.ThrowsAsync<NotificationConflictException>(() =>
            statusHandler.Handle(new UpdateSupportTicketStatusCommand(ticketA.TicketId, Guid.NewGuid(), SupportTicket.StatusInProgress, "Reopen"), CancellationToken.None));
        Assert.Equal("INVALID_STATUS_TRANSITION", invalidTransEx.Code);

        var msgHandler = new AddSupportTicketMessageCommandHandler(repo, notificationRepo, dispatcher, uow, opAScope);
        var closedMsgEx = await Assert.ThrowsAsync<NotificationConflictException>(() =>
            msgHandler.Handle(new AddSupportTicketMessageCommand(ticketA.TicketId, Guid.NewGuid(), "OPERATOR", true, "Follow up"), CancellationToken.None));
        Assert.Equal("TICKET_CLOSED", closedMsgEx.Code);
    }

    [Fact]
    public async Task StaffSupportScopeHttpAdapter_ParsesValidResponsesAndFailsClosedOnErrors()
    {
        var siteId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var httpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        httpContext.Request.Headers.Authorization = "Bearer staff-jwt";
        var accessor = new Microsoft.AspNetCore.Http.HttpContextAccessor { HttpContext = httpContext };
        var currentUser = new StubCurrentUser(Guid.NewGuid(), "OPERATOR");

        var okHandler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(new
            {
                success = true,
                data = new[] { new { siteId, tenantId } }
            }), System.Text.Encoding.UTF8, "application/json")
        }));
        var adapter = new SmartParking.NotificationAuditService.Infrastructure.Adapters.Outbound.StaffSupportScopeHttpAdapter(
            new HttpClient(okHandler) { BaseAddress = new Uri("https://user.test") },
            accessor,
            currentUser,
            NullLogger<SmartParking.NotificationAuditService.Infrastructure.Adapters.Outbound.StaffSupportScopeHttpAdapter>.Instance);

        var scope = await adapter.ResolveCurrentStaffScopeAsync();
        Assert.Contains(siteId, scope.SiteIds);
        Assert.Contains(tenantId, scope.TenantIds);

        var errHandler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized)));
        var errAdapter = new SmartParking.NotificationAuditService.Infrastructure.Adapters.Outbound.StaffSupportScopeHttpAdapter(
            new HttpClient(errHandler) { BaseAddress = new Uri("https://user.test") },
            accessor,
            currentUser,
            NullLogger<SmartParking.NotificationAuditService.Infrastructure.Adapters.Outbound.StaffSupportScopeHttpAdapter>.Instance);
        await Assert.ThrowsAsync<NotificationForbiddenException>(() => errAdapter.ResolveCurrentStaffScopeAsync());

        var badJsonHandler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("{not-json", System.Text.Encoding.UTF8, "application/json")
        }));
        var badJsonAdapter = new SmartParking.NotificationAuditService.Infrastructure.Adapters.Outbound.StaffSupportScopeHttpAdapter(
            new HttpClient(badJsonHandler) { BaseAddress = new Uri("https://user.test") },
            accessor,
            currentUser,
            NullLogger<SmartParking.NotificationAuditService.Infrastructure.Adapters.Outbound.StaffSupportScopeHttpAdapter>.Instance);
        await Assert.ThrowsAsync<NotificationForbiddenException>(() => badJsonAdapter.ResolveCurrentStaffScopeAsync());
    }

    private sealed class StubCurrentUser(Guid userId, string role) : SmartParking.NotificationAuditService.Application.Common.Interfaces.Services.ICurrentUserService
    {
        public Guid? UserId => userId;
        public string? UserRole => role;
        public bool IsAuthenticated => true;
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }

    private sealed class StubStaffScopeResolver(StaffSupportScope scope) : IStaffSupportScopeResolver
    {
        public Task<StaffSupportScope> ResolveCurrentStaffScopeAsync(CancellationToken ct = default) => Task.FromResult(scope);
    }

    private sealed class StubIdentityLookup(Guid expectedAccount, Guid userId) : IUserIdentityLookupPort
    {
        public Task<UserIdentityInfo?> GetByAccountIdAsync(Guid accountId, CancellationToken cancellationToken = default) =>
            Task.FromResult<UserIdentityInfo?>(accountId == expectedAccount ? new UserIdentityInfo(accountId, userId, "Driver A", "DRIVER") : null);
    }

    private sealed class FakeConsumeContext<T>(T message) : ConsumeContext<T> where T : class
    {
        public T Message => message;
        public CancellationToken CancellationToken => CancellationToken.None;
        public Guid? MessageId => Guid.NewGuid();
        public Guid? RequestId => null;
        public Guid? CorrelationId => null;
        public Guid? ConversationId => null;
        public Guid? InitiatorId => null;
        public DateTime? ExpirationTime => null;
        public Uri? SourceAddress => null;
        public Uri? DestinationAddress => null;
        public Uri? ResponseAddress => null;
        public Uri? FaultAddress => null;
        public DateTime? SentTime => DateTime.UtcNow;
        public Headers Headers => throw new NotImplementedException();
        public HostInfo Host => throw new NotImplementedException();
        public ReceiveContext ReceiveContext => throw new NotImplementedException();
        public SerializerContext SerializerContext => throw new NotImplementedException();
        public Task ConsumeCompleted => Task.CompletedTask;
        public IEnumerable<string> SupportedMessageTypes => [];
        public bool HasMessageType(Type messageType) => messageType.IsInstanceOfType(message);
        public bool TryGetMessage<TMessage>(out ConsumeContext<TMessage>? consumeContext) where TMessage : class { consumeContext = null; return false; }
        public void AddConsumeTask(Task task) { }
        public Task RespondAsync<TMessage>(TMessage message) where TMessage : class => Task.CompletedTask;
        public Task RespondAsync<TMessage>(TMessage message, IPipe<SendContext<TMessage>> sendPipe) where TMessage : class => Task.CompletedTask;
        public Task RespondAsync<TMessage>(TMessage message, IPipe<SendContext> sendPipe) where TMessage : class => Task.CompletedTask;
        public Task RespondAsync(object message) => Task.CompletedTask;
        public Task RespondAsync(object message, Type messageType) => Task.CompletedTask;
        public Task RespondAsync(object message, IPipe<SendContext> sendPipe) => Task.CompletedTask;
        public Task RespondAsync(object message, Type messageType, IPipe<SendContext> sendPipe) => Task.CompletedTask;
        public Task RespondAsync<TMessage>(object values) where TMessage : class => Task.CompletedTask;
        public Task RespondAsync<TMessage>(object values, IPipe<SendContext<TMessage>> sendPipe) where TMessage : class => Task.CompletedTask;
        public Task RespondAsync<TMessage>(object values, IPipe<SendContext> sendPipe) where TMessage : class => Task.CompletedTask;
        public void Respond<TMessage>(TMessage message) where TMessage : class { }
        public Task<ISendEndpoint> GetSendEndpoint(Uri address) => throw new NotImplementedException();
        public Task NotifyConsumed<TMessage>(ConsumeContext<TMessage> context, TimeSpan duration, string consumerType) where TMessage : class => Task.CompletedTask;
        public Task NotifyFaulted<TMessage>(ConsumeContext<TMessage> context, TimeSpan duration, string consumerType, Exception exception) where TMessage : class => Task.CompletedTask;
        public ConnectHandle ConnectPublishObserver(IPublishObserver observer) => throw new NotImplementedException();
        public Task Publish<TMessage>(TMessage message, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public Task Publish<TMessage>(TMessage message, IPipe<PublishContext<TMessage>> publishPipe, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public Task Publish<TMessage>(TMessage message, IPipe<PublishContext> publishPipe, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public Task Publish(object message, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task Publish(object message, IPipe<PublishContext> publishPipe, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task Publish(object message, Type messageType, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task Publish(object message, Type messageType, IPipe<PublishContext> publishPipe, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task Publish<TMessage>(object values, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public Task Publish<TMessage>(object values, IPipe<PublishContext<TMessage>> publishPipe, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public Task Publish<TMessage>(object values, IPipe<PublishContext> publishPipe, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public ConnectHandle ConnectSendObserver(ISendObserver observer) => throw new NotImplementedException();
        public Task NotifyConsumed(TimeSpan duration, string consumerType) => Task.CompletedTask;
        public Task NotifyFaulted(TimeSpan duration, string consumerType, Exception exception) => Task.CompletedTask;
        public bool HasPayloadType(Type payloadType) => false;
        public bool TryGetPayload<TPayload>(out TPayload payload) where TPayload : class { payload = null!; return false; }
        public TPayload GetOrAddPayload<TPayload>(PayloadFactory<TPayload> payloadFactory) where TPayload : class => throw new NotImplementedException();
        public TPayload AddOrUpdatePayload<TPayload>(PayloadFactory<TPayload> addFactory, UpdatePayloadFactory<TPayload> updateFactory) where TPayload : class => throw new NotImplementedException();
    }
}
