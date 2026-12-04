using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartParking.PaymentService.Application.Common.Interfaces;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Persistence.Adapters;
using SmartParking.PaymentService.Persistence.Outbox;
using SmartParking.PaymentService.Persistence.Repositories;

namespace SmartParking.PaymentService.Persistence;

public static class PersistenceDependencyInjection
{
    public static IServiceCollection AddPersistenceServices(
        this IServiceCollection services,
        IConfiguration? configuration = null)
    {
        services.AddDbContext<PaymentDbContext>((serviceProvider, options) =>
        {
            var config = configuration ?? serviceProvider.GetService<IConfiguration>();
            var connectionString = config?.GetConnectionString("Payment")
                                   ?? config?.GetConnectionString("DefaultConnection");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                // Fallback matching 229 database configuration
                connectionString = "Host=localhost;Port=5444;Database=smartpark_payment;Username=postgres;Password=postgres";
            }

            var connectionBuilder = new NpgsqlConnectionStringBuilder(connectionString);
            if (string.IsNullOrWhiteSpace(connectionBuilder.Username) ||
                connectionBuilder.Username.Equals("postgres", StringComparison.OrdinalIgnoreCase))
            {
                connectionBuilder.Username = "smartpark_payment";
            }

            var developmentPassword = Environment.GetEnvironmentVariable("SMARTPARK_DEV_PASSWORD");
            if (string.IsNullOrWhiteSpace(connectionBuilder.Password) ||
                connectionBuilder.Password.Contains('*') ||
                connectionBuilder.Password.Equals("replace-me", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(developmentPassword))
                {
                    throw new InvalidOperationException(
                        "Payment database password is not configured. Set SMARTPARK_DEV_PASSWORD or ConnectionStrings__Payment.");
                }

                connectionBuilder.Password = developmentPassword;
            }

            options.UseNpgsql(connectionBuilder.ConnectionString);
        });

        services.AddScoped<Application.Reservations.IReviewedTariffRepository, ReviewedTariffRepository>();
        services.AddScoped<IParkingTariffPort, TariffPersistenceAdapter>();
        services.AddScoped<ISiteTariffRepository, SiteTariffRepository>();
        services.AddScoped<Application.IDiscoveryPriceSource, DiscoveryPriceSource>();
        services.AddScoped<IPaymentOrderRepository, PaymentOrderRepository>();
        services.AddScoped<IPaymentTransactionRepository, PaymentTransactionRepository>();
        services.AddScoped<IProviderWebhookRepository, ProviderWebhookRepository>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IReservationQuoteRepository, ReservationQuoteRepository>();
        services.AddScoped<IRefundRequestRepository, RefundRequestRepository>();
        services.AddScoped<ISubscriptionFinancialTermRepository, SubscriptionFinancialTermRepository>();
        services.AddScoped<ISubscriptionClosureCompensationRepository, SubscriptionClosureCompensationRepository>();
        services.AddScoped<IPassRevenueRepository, PassRevenueRepository>();
        services.AddScoped<IParkingRevenueRepository, ParkingRevenueRepository>();
        services.AddScoped<IEventPublisher, OutboxEventPublisher>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPaymentIntegrationHistoryRepository, PaymentIntegrationHistoryRepository>();
        services.AddScoped<ICheckoutBindingRepository, CheckoutBindingRepository>();
        services.AddScoped<Application.Integrations.ICheckoutBindingInventoryRepository, CheckoutBindingInventoryRepository>();

        return services;
    }
}
