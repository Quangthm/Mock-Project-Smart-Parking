using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.Contracts.Facility;
using SmartParking.FacilityService.Application.Common.Interfaces.Services;
using SmartParking.FacilityService.Persistence;

namespace SmartParking.FacilityService.Infrastructure.Messaging;

public static class FacilityMessaging
{
    public static IServiceCollection AddFacilityMessaging(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var layoutOutboxEnabled = configuration.GetValue<bool>("Messaging:LayoutOutboxEnabled");
        var deliveryConfigured = configuration["Messaging:OutboxDeliveryEnabled"];
        var deliveryExplicitlyEnabled = !string.IsNullOrWhiteSpace(deliveryConfigured) && configuration.GetValue<bool>("Messaging:OutboxDeliveryEnabled");
        var deliveryEnabled = configuration.GetValue("Messaging:OutboxDeliveryEnabled", true);

        // Required authoritative domain facts always use durable EF Bus Outbox publishers,
        // completely independent of the optional UI hint flag Messaging:LayoutOutboxEnabled.
        services.AddScoped<IFacilityCapacityRestrictionPublisher, MassTransitFacilityCapacityRestrictionPublisher>();
        services.AddScoped<IFacilityMaintenancePublisher, MassTransitFacilityMaintenancePublisher>();
        services.AddScoped<IFacilityStructurePublisher, MassTransitFacilityStructurePublisher>();

        if (layoutOutboxEnabled)
            services.AddScoped<ILayoutInvalidationPublisher, MassTransitLayoutInvalidationPublisher>();
        else
            services.AddScoped<ILayoutInvalidationPublisher, NoOpLayoutInvalidationPublisher>();

        var restrictedUser = configuration["ReservationAdmission:BrokerUser"];
        var restrictedPassword = configuration["ReservationAdmission:BrokerPassword"];
        var reservationBrokerConfigured = !string.IsNullOrWhiteSpace(restrictedUser) &&
            !string.IsNullOrWhiteSpace(restrictedPassword);
        if (string.IsNullOrWhiteSpace(restrictedUser) != string.IsNullOrWhiteSpace(restrictedPassword))
            throw new InvalidOperationException("Configure restricted Facility broker credentials.");

        var amqp = configuration["RabbitMq:ConnectionString"]
            ?? configuration.GetConnectionString("RabbitMq");
        var hasUri = !reservationBrokerConfigured && !string.IsNullOrWhiteSpace(amqp) && Uri.TryCreate(amqp, UriKind.Absolute, out _);
        var hostName = configuration["SMARTPARK_RABBITMQ_HOST"] ?? "127.0.0.1";
        var port = configuration.GetValue<ushort?>("SMARTPARK_RABBITMQ_PORT") ?? 5672;
        var vhost = configuration["SMARTPARK_RABBITMQ_VHOST"] ?? "smartpark";
        var user = reservationBrokerConfigured ? restrictedUser! : (configuration["SMARTPARK_RABBITMQ_USER"] ?? "smartpark");
        var password = reservationBrokerConfigured ? restrictedPassword : configuration["SMARTPARK_RABBITMQ_PASSWORD"];

        var hasBrokerConfig = reservationBrokerConfigured || hasUri || !string.IsNullOrWhiteSpace(password);
        if (!hasBrokerConfig && (layoutOutboxEnabled || deliveryExplicitlyEnabled))
            throw new InvalidOperationException("Configure RabbitMq:ConnectionString or SMARTPARK_RABBITMQ_PASSWORD when broker delivery or layout outbox is enabled.");

        services.AddMassTransit(registration =>
        {
            if (reservationBrokerConfigured)
                registration.AddConsumer<ReservationSlotConsumer>();

            registration.AddEntityFrameworkOutbox<ParkingDbContext>(outbox =>
            {
                outbox.UsePostgres();
                outbox.QueryDelay = TimeSpan.FromSeconds(1);
                outbox.UseBusOutbox(bus =>
                {
                    if (!hasBrokerConfig || !deliveryEnabled)
                        bus.DisableDeliveryService();
                });
                if (!hasBrokerConfig)
                    outbox.DisableInboxCleanupService();
            });

            if (hasBrokerConfig)
            {
                registration.UsingRabbitMq((context, bus) =>
                {
                    if (hasUri)
                    {
                        bus.Host(UriFromAmqp(amqp!));
                    }
                    else
                    {
                        bus.Host(hostName, port, vhost, host =>
                        {
                            host.Username(user);
                            host.Password(password!);
                        });
                    }

                    if (reservationBrokerConfigured)
                    {
                        bus.ReceiveEndpoint("facility-reservation-slot-v1", endpoint =>
                        {
                            endpoint.ConfigureConsumeTopology = false;
                            endpoint.UseMessageRetry(r => r.Interval(2, TimeSpan.FromMilliseconds(250)));
                            endpoint.UseInMemoryOutbox(context);
                            endpoint.ConfigureConsumer<ReservationSlotConsumer>(context);
                        });
                    }

                    // Required authoritative facts always bind durable fanout exchanges regardless of LayoutOutboxEnabled.
                    bus.Message<FacilityCapacityRestrictedV1>(message =>
                        message.SetEntityName(FacilityCapacityRestrictionTopology.RestrictedExchangeName));
                    bus.Publish<FacilityCapacityRestrictedV1>(publish =>
                    {
                        publish.Durable = true;
                        publish.AutoDelete = false;
                        publish.ExchangeType = "fanout";
                    });
                    bus.Message<FacilityCapacityRestrictionReleasedV1>(message =>
                        message.SetEntityName(FacilityCapacityRestrictionTopology.ReleasedExchangeName));
                    bus.Publish<FacilityCapacityRestrictionReleasedV1>(publish =>
                    {
                        publish.Durable = true;
                        publish.AutoDelete = false;
                        publish.ExchangeType = "fanout";
                    });

                    bus.Message<FacilityMaintenanceChangedV1>(message =>
                        message.SetEntityName(FacilityMaintenanceTopology.ChangedExchangeName));
                    bus.Publish<FacilityMaintenanceChangedV1>(publish =>
                    {
                        publish.Durable = true;
                        publish.AutoDelete = false;
                        publish.ExchangeType = "fanout";
                    });

                    bus.Message<FacilityStructureChangedV1>(message =>
                        message.SetEntityName(FacilityStructureTopology.ChangedExchangeName));
                    bus.Publish<FacilityStructureChangedV1>(publish =>
                    {
                        publish.Durable = true;
                        publish.AutoDelete = false;
                        publish.ExchangeType = "fanout";
                    });

                    if (layoutOutboxEnabled)
                    {
                        bus.Message<LayoutInvalidatedV1>(message =>
                            message.SetEntityName(LayoutInvalidationResources.ExchangeName));
                        bus.Publish<LayoutInvalidatedV1>(publish =>
                        {
                            publish.Durable = true;
                            publish.AutoDelete = false;
                            publish.ExchangeType = "fanout";
                        });
                    }
                });
            }
            else
            {
                // Capture-only mode for offline/test hosts without broker credentials:
                // EF Bus Outbox still captures scoped IPublishEndpoint calls into OutboxMessage rows.
                registration.UsingInMemory((context, cfg) => { });
            }
        });

        return services;
    }

    private static Uri UriFromAmqp(string connectionString) => new(connectionString);
}
