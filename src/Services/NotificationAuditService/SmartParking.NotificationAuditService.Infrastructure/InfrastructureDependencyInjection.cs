using MassTransit;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Services;
using SmartParking.NotificationAuditService.Infrastructure.Adapters.Delivery;
using SmartParking.NotificationAuditService.Infrastructure.Adapters.Outbound;
using SmartParking.NotificationAuditService.Infrastructure.Consumers;
using SmartParking.NotificationAuditService.Infrastructure.Options;
using SmartParking.NotificationAuditService.Infrastructure.Security;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.PaymentService.Domain.Events;

namespace SmartParking.NotificationAuditService.Infrastructure;

public static class InfrastructureDependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.Configure<JwtValidationOptions>(configuration.GetSection(JwtValidationOptions.SectionName));
        services.AddHttpClient(JwksSigningKeyProvider.HttpClientName);
        services.AddSingleton<IJwksSigningKeyProvider, JwksSigningKeyProvider>();

        var userServiceBaseUrl = configuration["Services:User"] ?? "http://localhost:5035/";
        var internalServiceKey = configuration["Services:Key"];
        services.AddHttpClient("UserServiceClient", client =>
        {
            client.BaseAddress = new Uri(userServiceBaseUrl);
            client.Timeout = TimeSpan.FromSeconds(10);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        services.AddScoped<IUserIdentityLookupPort>(provider =>
        {
            var factory = provider.GetRequiredService<IHttpClientFactory>();
            var logger = provider.GetRequiredService<ILogger<UserIdentityHttpAdapter>>();
            return new UserIdentityHttpAdapter(
                factory.CreateClient("UserServiceClient"),
                logger,
                internalServiceKey);
        });

        services.AddScoped<IStaffSupportScopeResolver>(provider =>
        {
            var factory = provider.GetRequiredService<IHttpClientFactory>();
            var accessor = provider.GetRequiredService<IHttpContextAccessor>();
            var currentUser = provider.GetRequiredService<ICurrentUserService>();
            var logger = provider.GetRequiredService<ILogger<StaffSupportScopeHttpAdapter>>();
            return new StaffSupportScopeHttpAdapter(
                factory.CreateClient("UserServiceClient"),
                accessor,
                currentUser,
                logger);
        });

        // Delivery Adapters (Local Fixtures) & Dispatcher
        services.AddScoped<INotificationChannelAdapter, InAppDeliveryAdapter>();
        services.AddScoped<INotificationChannelAdapter, LocalEmailCaptureAdapter>();
        services.AddScoped<INotificationChannelAdapter, LocalSmsFixtureAdapter>();
        services.AddScoped<INotificationChannelAdapter, LocalPushFixtureAdapter>();
        services.AddScoped<INotificationDispatcher, NotificationDispatcher>();

        var useInMemory = configuration.GetValue<bool>("RabbitMQ:UseInMemory");

        services.AddMassTransit(x =>
        {
            x.SetKebabCaseEndpointNameFormatter();

            x.AddConsumer<AuditProjectionConsumer>();
            x.AddConsumer<ReservationNotificationConsumer>();
            x.AddConsumer<PaymentNotificationConsumer>();
            x.AddConsumer<AppealStatusNotificationConsumer>();
            x.AddConsumer<RefundStatusNotificationConsumer>();

            if (useInMemory)
            {
                x.UsingInMemory((context, cfg) =>
                {
                    cfg.ReceiveEndpoint("notification-audit-service.payment-succeeded", e =>
                    {
                        e.PrefetchCount = 32;
                        e.ConcurrentMessageLimit = 16;
                        e.UseMessageRetry(r => r.Intervals(
                            TimeSpan.FromSeconds(2),
                            TimeSpan.FromSeconds(5),
                            TimeSpan.FromSeconds(10)));

                        e.ConfigureConsumer<PaymentNotificationConsumer>(context);
                    });

                    cfg.ReceiveEndpoint("notification-audit-service.reservation-confirmed", e =>
                    {
                        e.PrefetchCount = 32;
                        e.ConcurrentMessageLimit = 16;
                        e.UseMessageRetry(r => r.Intervals(
                            TimeSpan.FromSeconds(2),
                            TimeSpan.FromSeconds(5),
                            TimeSpan.FromSeconds(10)));

                        e.ConfigureConsumer<ReservationNotificationConsumer>(context);
                    });

                    cfg.ReceiveEndpoint("notification-audit-service.appeal-status-changed", e =>
                    {
                        e.PrefetchCount = 32;
                        e.ConcurrentMessageLimit = 16;
                        e.UseMessageRetry(r => r.Intervals(
                            TimeSpan.FromSeconds(2),
                            TimeSpan.FromSeconds(5),
                            TimeSpan.FromSeconds(10)));

                        e.ConfigureConsumer<AppealStatusNotificationConsumer>(context);
                    });

                    cfg.ReceiveEndpoint("notification-audit-service.refund-status-changed", e =>
                    {
                        e.PrefetchCount = 32;
                        e.ConcurrentMessageLimit = 16;
                        e.UseMessageRetry(r => r.Intervals(
                            TimeSpan.FromSeconds(2),
                            TimeSpan.FromSeconds(5),
                            TimeSpan.FromSeconds(10)));

                        e.ConfigureConsumer<RefundStatusNotificationConsumer>(context);
                    });

                    cfg.ConfigureEndpoints(context);
                });
            }
            else
            {
                x.UsingRabbitMq((context, cfg) =>
                {
                    var options = configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>()
                                  ?? new RabbitMqOptions();

                    cfg.Host(options.Host, options.Port, options.VirtualHost, h =>
                    {
                        h.Username(options.Username);
                        h.Password(options.Password);
                    });

                    cfg.Message<PaymentSucceededV1>(message =>
                        message.SetEntityName("smartpark.payment.payment-succeeded.v1"));
                    cfg.Message<SmartParking.PaymentService.Domain.Events.RefundStatusChangedV1>(message =>
                        message.SetEntityName("smartpark.payment.refund-status-changed.v1"));
                    cfg.Message<ReservationConfirmedV1>(message =>
                        message.SetEntityName("smartpark.operations.reservation-confirmed.v1"));
                    cfg.Message<SmartParking.OperationService.Application.Contracts.Appeals.AppealStatusChangedV1>(message =>
                        message.SetEntityName("smartpark.operations.appeal-status-changed.v1"));

                    cfg.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(1)));

                    cfg.ReceiveEndpoint("notification-audit-service.payment-succeeded", e =>
                    {
                        e.PrefetchCount = 32;
                        e.ConcurrentMessageLimit = 16;
                        e.UseMessageRetry(r => r.Intervals(
                            TimeSpan.FromSeconds(2),
                            TimeSpan.FromSeconds(5),
                            TimeSpan.FromSeconds(10)));

                        e.ConfigureConsumeTopology = false;
                        e.Bind("smartpark.payment.payment-succeeded.v1", b =>
                        {
                            b.ExchangeType = "fanout";
                            b.Durable = true;
                            b.AutoDelete = false;
                        });

                        e.ConfigureConsumer<PaymentNotificationConsumer>(context);
                    });

                    cfg.ReceiveEndpoint("notification-audit-service.reservation-confirmed", e =>
                    {
                        e.PrefetchCount = 32;
                        e.ConcurrentMessageLimit = 16;
                        e.UseMessageRetry(r => r.Intervals(
                            TimeSpan.FromSeconds(2),
                            TimeSpan.FromSeconds(5),
                            TimeSpan.FromSeconds(10)));

                        e.ConfigureConsumeTopology = false;
                        e.Bind("smartpark.operations.reservation-confirmed.v1", b =>
                        {
                            b.ExchangeType = "fanout";
                            b.Durable = true;
                            b.AutoDelete = false;
                        });

                        e.ConfigureConsumer<ReservationNotificationConsumer>(context);
                    });

                    cfg.ReceiveEndpoint("notification-audit-service.appeal-status-changed", e =>
                    {
                        e.PrefetchCount = 32;
                        e.ConcurrentMessageLimit = 16;
                        e.UseMessageRetry(r => r.Intervals(
                            TimeSpan.FromSeconds(2),
                            TimeSpan.FromSeconds(5),
                            TimeSpan.FromSeconds(10)));
                        e.ConfigureConsumeTopology = false;
                        e.Bind("smartpark.operations.appeal-status-changed.v1", b =>
                        {
                            b.ExchangeType = "fanout";
                            b.Durable = true;
                            b.AutoDelete = false;
                        });
                        e.ConfigureConsumer<AppealStatusNotificationConsumer>(context);
                    });

                    cfg.ReceiveEndpoint("notification-audit-service.refund-status-changed", e =>
                    {
                        e.PrefetchCount = 32;
                        e.ConcurrentMessageLimit = 16;
                        e.UseMessageRetry(r => r.Intervals(
                            TimeSpan.FromSeconds(2),
                            TimeSpan.FromSeconds(5),
                            TimeSpan.FromSeconds(10)));
                        e.ConfigureConsumeTopology = false;
                        e.Bind("smartpark.payment.refund-status-changed.v1", b =>
                        {
                            b.ExchangeType = "fanout";
                            b.Durable = true;
                            b.AutoDelete = false;
                        });
                        e.ConfigureConsumer<RefundStatusNotificationConsumer>(context);
                    });

                    cfg.ConfigureEndpoints(context);
                });
            }
        });

        return services;
    }
}
