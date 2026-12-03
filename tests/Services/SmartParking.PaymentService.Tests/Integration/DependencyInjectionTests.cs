using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.PaymentService.Application;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.DTOs.Payments;
using SmartParking.PaymentService.Application.Usecase.CalculateParkingFee;
using SmartParking.PaymentService.Application.Usecase.GetPaymentStatus;
using SmartParking.PaymentService.Application.Usecase.InitiateCheckout;
using SmartParking.PaymentService.Application.Usecase.ProcessWebhook;
using SmartParking.PaymentService.Application.Usecase.SimulateDemoPayment;
using SmartParking.PaymentService.Domain.Pricing;
using SmartParking.PaymentService.Infrastructure;
using SmartParking.PaymentService.Persistence;
using SmartParking.PaymentService.Persistence.Adapters;

namespace SmartParking.PaymentService.Tests.Integration;

public class DependencyInjectionTests
{
    [Fact]
    public void ServiceProvider_ShouldResolveAllRequiredDependencies_WithoutExceptions()
    {
        var services = new ServiceCollection();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RabbitMQ:UseInMemory"] = "true",
                ["ConnectionStrings:Payment"] = "Host=localhost;Port=5444;Database=smartpark_payment;Username=postgres;Password=postgres",
                ["Services:OperationService:BaseUrl"] = "http://localhost:5002/"
            })
            .Build();

        services.AddLogging();
        services.AddApplicationServices();
        services.AddInfrastructureServices(configuration);
        services.AddPersistenceServices(configuration);

        var provider = services.BuildServiceProvider();

        // 1. Domain Engine
        var calculator = provider.GetService<IParkingPricingCalculator>();
        Assert.NotNull(calculator);

        // 2. MediatR
        var mediator = provider.GetService<IMediator>();
        Assert.NotNull(mediator);

        // 3. Validators
        Assert.NotNull(provider.GetService<IValidator<CalculateParkingFeeQuery>>());
        Assert.NotNull(provider.GetService<IValidator<InitiatePaymentCheckoutCommand>>());
        Assert.NotNull(provider.GetService<IValidator<ProcessPayOsWebhookCommand>>());
        Assert.NotNull(provider.GetService<IValidator<GetPaymentStatusQuery>>());
        Assert.NotNull(provider.GetService<IValidator<SmartParking.PaymentService.Application.Usecase.PrepareParkingFeeOrder.PrepareParkingFeeOrderCommand>>());
        Assert.NotNull(provider.GetService<IValidator<SmartParking.PaymentService.Application.Usecase.CollectCashPayment.CollectCashPaymentCommand>>());
        Assert.NotNull(provider.GetService<IValidator<SimulateDemoPayOsPaymentCommand>>());

        // 4. CQRS Handlers
        Assert.NotNull(provider.GetService<IRequestHandler<CalculateParkingFeeQuery, PricingCalculationResult>>());
        Assert.NotNull(provider.GetService<IRequestHandler<InitiatePaymentCheckoutCommand, PaymentCheckoutResponseDto>>());
        Assert.NotNull(provider.GetService<IRequestHandler<ProcessPayOsWebhookCommand, ProcessPayOsWebhookResult>>());
        Assert.NotNull(provider.GetService<IRequestHandler<SimulateDemoPayOsPaymentCommand, PaymentTransactionStatusDto>>());
        Assert.NotNull(provider.GetService<IRequestHandler<GetPaymentStatusQuery, PaymentTransactionStatusDto>>());
        Assert.NotNull(provider.GetService<IRequestHandler<SmartParking.PaymentService.Application.Usecase.PrepareParkingFeeOrder.PrepareParkingFeeOrderCommand, SmartParking.PaymentService.Application.DTOs.Invoices.PrepareParkingFeeOrderResponseDto>>());
        Assert.NotNull(provider.GetService<IRequestHandler<SmartParking.PaymentService.Application.Usecase.CollectCashPayment.CollectCashPaymentCommand, SmartParking.PaymentService.Application.DTOs.Invoices.CustomerInvoiceResponseDto>>());
        Assert.NotNull(provider.GetService<IRequestHandler<SmartParking.PaymentService.Application.Usecase.GetInvoice.GetInvoiceByIdQuery, SmartParking.PaymentService.Application.DTOs.Invoices.CustomerInvoiceResponseDto>>());
        Assert.NotNull(provider.GetService<IRequestHandler<SmartParking.PaymentService.Application.Usecase.GetInvoice.GetInvoiceByOrderIdQuery, SmartParking.PaymentService.Application.DTOs.Invoices.CustomerInvoiceResponseDto>>());
        Assert.NotNull(provider.GetService<IRequestHandler<SmartParking.PaymentService.Application.Usecase.GetInvoice.GetInvoiceBySessionIdQuery, SmartParking.PaymentService.Application.DTOs.Invoices.CustomerInvoiceResponseDto>>());

        // 5. Hexagonal Ports & Persistence Adapters
        var tariffPort = provider.GetService<IParkingTariffPort>();
        Assert.NotNull(tariffPort);
        Assert.IsType<TariffPersistenceAdapter>(tariffPort);
        using (var portScope = provider.CreateScope())
        {
            Assert.NotNull(portScope.ServiceProvider.GetService<IPayOsWebhookSimulatorPort>());
        }

        // 6. Persistence Repositories & UnitOfWork
        using var scope = provider.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetService<IPaymentOrderRepository>());
        Assert.NotNull(scope.ServiceProvider.GetService<IPaymentTransactionRepository>());
        Assert.NotNull(scope.ServiceProvider.GetService<IProviderWebhookRepository>());
        Assert.NotNull(scope.ServiceProvider.GetService<IInvoiceRepository>());
        Assert.NotNull(scope.ServiceProvider.GetService<SmartParking.PaymentService.Application.Common.Interfaces.IEventPublisher>());
        Assert.NotNull(scope.ServiceProvider.GetService<SmartParking.PaymentService.Application.Common.Interfaces.ICurrentActor>());
        Assert.NotNull(scope.ServiceProvider.GetService<IUnitOfWork>());
    }
}
