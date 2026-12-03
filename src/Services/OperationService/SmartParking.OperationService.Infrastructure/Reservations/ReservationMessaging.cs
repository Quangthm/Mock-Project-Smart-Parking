using SmartParking.Contracts.ReservationPayments;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MassTransit;
using SmartParking.Contracts.Audit;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartParking.Contracts.AccountAccess;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Infrastructure.Messaging;

namespace SmartParking.OperationService.Infrastructure.Reservations;

public static class ReservationMessaging
{
    public static IServiceCollection AddReservationMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ReservationAdmissionOptions>()
            .Configure(options =>
            {
                var value = configuration["ReservationAdmission:OverallTimeoutSeconds"];
                if (!string.IsNullOrEmpty(value)) options.OverallTimeoutSeconds = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            })
            .Validate(o => o.OverallTimeoutSeconds is >= 1 and <= 90, "Admission timeout must be 1 through 90 seconds.")
            .ValidateOnStart();
        services.AddReservationScheduler(configuration);
        services.AddScoped<CancellationMessages>();
        services.AddScoped<ICancellationMessages>(provider => provider.GetRequiredService<CancellationMessages>());
        services.AddScoped<ICancellationSagaStarter>(provider => provider.GetRequiredService<CancellationMessages>());
        var layoutRelayEnabled = configuration.GetValue<bool>("Messaging:LayoutRelayEnabled");
        var layoutRelayQueueName = configuration["Messaging:LayoutRelayQueueName"];
        if (string.IsNullOrWhiteSpace(layoutRelayQueueName))
            layoutRelayQueueName = FacilityLayoutInvalidationTopology.QueueName;
        services.AddScoped<AdmissionMessages>();
        services.AddScoped<IAdmissionMessages>(provider => provider.GetRequiredService<AdmissionMessages>());
        services.AddScoped<IQuoteAdmissionStarter>(provider => provider.GetRequiredService<AdmissionMessages>());
        services.AddScoped<IOperationsAuditPublisher, OperationsAuditPublisher>();
        services.AddScoped<IAccountAccessRequester, AccountAccessRequester>();
        services.AddScoped<IReservationFactsPublisher, ReservationFactsPublisher>();
        var brokerUser = configuration["ReservationAdmission:BrokerUser"];
        var brokerPassword = configuration["ReservationAdmission:BrokerPassword"];
        if (string.IsNullOrWhiteSpace(brokerUser) || string.IsNullOrWhiteSpace(brokerPassword))
            throw new InvalidOperationException("Configure Operations broker credentials for enabled messaging.");
        services.AddMassTransit(registration =>
        {
            registration.AddConsumer<AccountAccessDecisionConsumer>();
            registration.AddConsumer<CancellationFinalizationConsumer>();
            registration.AddSagaStateMachine<ReservationCancellationMachine, Persistence.Entities.ReservationCancellationState>()
                .EntityFrameworkRepository(repository =>
                {
                    repository.ConcurrencyMode = ConcurrencyMode.Pessimistic;
                    repository.ExistingDbContext<ReservationDbContext>();
                    repository.UsePostgres();
                });
            registration.AddConsumer<AppealRefundStatusSyncedConsumer>();
            if (layoutRelayEnabled)
                registration.AddConsumer<LayoutInvalidatedConsumer>();
            registration.AddConsumer<QuoteEvaluationConsumer>();
            registration.AddConsumer<PlateDecisionConsumer>();
            registration.AddConsumer<SlotDecisionConsumer>();
            registration.AddSagaStateMachine<ReservationAdmissionMachine, Persistence.Entities.ReservationAdmissionState>()
                .EntityFrameworkRepository(repository =>
                {
                    repository.ConcurrencyMode = ConcurrencyMode.Pessimistic;
                    repository.ExistingDbContext<ReservationDbContext>();
                    repository.UsePostgres();
                });
            registration.AddConsumer<RegisterReservationDeadlineConsumer>();
            registration.AddConsumer<ReservationProgressConsumer>();
            registration.AddConsumer<ReservationZeroReceiptIssuedConsumer>();
            registration.AddConsumer<ReservationCheckoutChangedConsumer>();
            registration.AddConsumer<ReservationPaymentSucceededConsumer>();
            registration.AddConsumer<PassSubscriptionPaymentSucceededConsumer>();
            registration.AddConsumer<ReservationPaymentSucceededNotificationConsumer>();
            registration.AddConsumer<PaymentSucceededConsumer>();
            registration.AddEntityFrameworkOutbox<ReservationDbContext>(outbox =>
            {
                outbox.UsePostgres();
                outbox.QueryDelay = TimeSpan.FromSeconds(1);
                outbox.UseBusOutbox();
            });
            registration.UsingRabbitMq((context, bus) =>
            {
                bus.Host(configuration["SMARTPARK_RABBITMQ_HOST"] ?? "127.0.0.1",
                    configuration.GetValue<ushort?>("SMARTPARK_RABBITMQ_PORT") ?? 5672,
                    configuration["SMARTPARK_RABBITMQ_VHOST"] ?? "smartpark", host =>
                    {
                        host.Username(brokerUser);
                        host.Password(brokerPassword);
                    });
                bus.Message<PaymentSucceededV1>(message => message.SetEntityName("smartpark.payment.payment-succeeded.v1"));
                bus.Message<Application.Contracts.Appeals.AppealStatusChangedV1>(message =>
                    message.SetEntityName(Application.Contracts.Appeals.AppealNotificationEndpoints.AppealStatusChangedExchange));
                bus.Message<Infrastructure.Messaging.RefundStatusChangedV1>(message =>
                    message.SetEntityName(Application.Contracts.Appeals.AppealNotificationEndpoints.RefundStatusChangedExchange));
                bus.Message<FacilityLayoutInvalidatedMessage>(message => message.SetEntityName(FacilityLayoutInvalidationTopology.ExchangeName));
                bus.ReceiveEndpoint(Application.Contracts.Appeals.AppealNotificationEndpoints.OperationsRefundSyncQueue, endpoint =>
                {
                    endpoint.UseMessageRetry(retry => retry.Intervals(
                        TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
                    endpoint.ConfigureConsumer<AppealRefundStatusSyncedConsumer>(context);
                });
                if (layoutRelayEnabled)
                {
                    bus.ReceiveEndpoint(layoutRelayQueueName, endpoint =>
                    {
                        endpoint.UseMessageRetry(retry => retry.Intervals(
                            TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
                        endpoint.ConfigureConsumer<LayoutInvalidatedConsumer>(context);
                    });
                }
                bus.ReceiveEndpoint("smartpark-operation-payment-succeeded-v1", endpoint =>
                {
                    endpoint.UseMessageRetry(retry => retry.Intervals(
                        TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
                    endpoint.ConfigureConsumer<PaymentSucceededConsumer>(context);
                });
                bus.ReceiveEndpoint("smartpark-operation-monthly-pass-payment-succeeded-v1", endpoint =>
                {
                    endpoint.UseMessageRetry(retry => retry.Intervals(
                        TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
                    endpoint.UseEntityFrameworkOutbox<ReservationDbContext>(context);
                    endpoint.ConfigureConsumer<PassSubscriptionPaymentSucceededConsumer>(context);
                });
                bus.ReceiveEndpoint("smartpark-operation-reservation-payment-succeeded-v1", endpoint =>
                {
                    endpoint.UseMessageRetry(retry => retry.Intervals(
                        TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
                    endpoint.UseEntityFrameworkOutbox<ReservationDbContext>(context);
                    endpoint.ConfigureConsumer<ReservationPaymentSucceededConsumer>(context);
                });
                bus.ReceiveEndpoint(ReservationPaymentSucceededNotificationConsumer.Queue, endpoint =>
                {
                    endpoint.UseMessageRetry(retry => retry.Intervals(
                        TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
                    endpoint.ConfigureConsumer<ReservationPaymentSucceededNotificationConsumer>(context);
                });
                bus.Message<OperationsGateAuditV1>(message => message.SetEntityName(OperationsAuditTopology.Exchange));
                bus.Message<ReservationConfirmedV1>(message => message.SetEntityName("smartpark.operations.reservation-confirmed.v1"));
                bus.Message<ReservationHoldChangedV1>(message => message.SetEntityName("smartpark.operations.reservation-hold-changed.v1"));
                bus.ReceiveEndpoint(AdmissionMessages.DeadlineQueue, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.UseMessageRetry(r => r.Intervals(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
                    endpoint.UseEntityFrameworkOutbox<ReservationDbContext>(context);
                    endpoint.ConfigureConsumer<RegisterReservationDeadlineConsumer>(context);
                });
                bus.ReceiveEndpoint(ReservationProgressPublisher.Queue, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(1)));
                    endpoint.ConfigureConsumer<ReservationProgressConsumer>(context);
                });
                bus.ReceiveEndpoint(ReservationPaymentEndpoints.ZeroReceipt, endpoint =>
                {
                    endpoint.UseMessageRetry(retry => retry.Intervals(
                        TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.UseEntityFrameworkOutbox<ReservationDbContext>(context);
                    endpoint.ConfigureConsumer<ReservationZeroReceiptIssuedConsumer>(context);
                });
                bus.ReceiveEndpoint(ReservationPaymentEndpoints.CheckoutChanged, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.ConfigureConsumer<ReservationCheckoutChangedConsumer>(context);
                });
                bus.Message<ReservationAvailabilityChangedV1>(message => message.SetEntityName("smartpark.operations.reservation-availability-changed.v1"));
                bus.Message<FacilityStructureAppliedV1>(message => message.SetEntityName("smartpark.operations.facility-structure-applied.v1"));
                bus.Publish<FacilityStructureAppliedV1>(publish =>
                { publish.Durable = true; publish.AutoDelete = false; publish.ExchangeType = "fanout"; });
                bus.Publish<ReservationHoldChangedV1>(publish =>
                { publish.Durable = true; publish.AutoDelete = false; publish.ExchangeType = "fanout"; });
                bus.Publish<ReservationAvailabilityChangedV1>(publish =>
                { publish.Durable = true; publish.AutoDelete = false; publish.ExchangeType = "fanout"; });
                bus.Publish<ReservationConfirmedV1>(publish =>
                { publish.Durable = true; publish.AutoDelete = false; publish.ExchangeType = "fanout"; });
                bus.Publish<OperationsGateAuditV1>(publish =>
                {
                    publish.Durable = true;
                    publish.AutoDelete = false;
                    publish.ExchangeType = "fanout";
                });
                // Audit owner provisions/binds the durable queue before relay is enabled.
                bus.ReceiveEndpoint("operations-reservation-plate-results-v1", endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.UseEntityFrameworkOutbox<ReservationDbContext>(context);
                    endpoint.ConfigureConsumer<PlateDecisionConsumer>(context);
                });
                bus.ReceiveEndpoint("operations-reservation-slot-results-v1", endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.UseEntityFrameworkOutbox<ReservationDbContext>(context);
                    endpoint.ConfigureConsumer<SlotDecisionConsumer>(context);
                });
                bus.ReceiveEndpoint(AdmissionMessages.EvaluationQueue, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(1)));
                    endpoint.ConfigureConsumer<QuoteEvaluationConsumer>(context);
                });
                bus.ReceiveEndpoint(AdmissionMessages.SagaQueue, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.UseMessageRetry(r => r.Interval(3, TimeSpan.FromMilliseconds(250)));
                    endpoint.UseEntityFrameworkOutbox<ReservationDbContext>(context);
                    endpoint.ConfigureSaga<Persistence.Entities.ReservationAdmissionState>(context);
                });
                bus.ReceiveEndpoint(CancellationMessages.FinalizationQueue, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(1)));
                    endpoint.ConfigureConsumer<CancellationFinalizationConsumer>(context);
                });
                bus.ReceiveEndpoint(CancellationMessages.SagaQueue, endpoint =>
                {
                    endpoint.ConfigureConsumeTopology = false;
                    endpoint.UseMessageRetry(r => r.Interval(3, TimeSpan.FromMilliseconds(250)));
                    endpoint.UseEntityFrameworkOutbox<ReservationDbContext>(context);
                    endpoint.ConfigureSaga<Persistence.Entities.ReservationCancellationState>(context);
                });
                bus.ReceiveEndpoint(AccountAccessEndpoints.Decisions, endpoint =>
                {
                    endpoint.UseMessageRetry(retry =>
                    {
                        retry.Handle<Npgsql.NpgsqlException>(error => error.IsTransient);
                        retry.Interval(1, TimeSpan.FromMilliseconds(250));
                    });
                    endpoint.UseEntityFrameworkOutbox<ReservationDbContext>(context);
                    endpoint.ConfigureConsumer<AccountAccessDecisionConsumer>(context);
                });
            });
        });
        services.Configure<MassTransitHostOptions>(options => options.WaitUntilStarted = false);
        services.AddHostedService<PassSubscriptionAuthorizationWorker>();
        services.AddScoped<IReservationProgressPublisher, ReservationProgressPublisher>();
        return services;
    }
}
