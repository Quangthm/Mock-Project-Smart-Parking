using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UserService.API;
using UserService.API.Hubs;
using UserService.Application.Common.Interfaces.MessageBroker;
using UserService.Application.Common.Interfaces.Services;
using UserService.Infrastructure.Messaging;

namespace SmartParking.UserService.Tests;

public sealed class AccessRevocationCompositionTests
{
    [Fact]
    public async Task ApiCompositionResolvesThePublisherAndTheScopedRevocationNotifier()
    {
        using var key = RSA.Create(2048);
        await using var app = await UserHost.BuildAsync(["--environment", "Testing"], builder =>
        {
            builder.Host.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = true;
                options.ValidateScopes = true;
            });
            builder.Logging.ClearProviders();
            builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:User"] = "Host=127.0.0.1;Database=composition_only;Username=composition_only",
                ["Messaging:Enabled"] = "false",
                ["Services:Parking"] = "http://parking.test/",
                ["ReservationAdmission:BrokerUser"] = "fixture-user",
                ["ReservationAdmission:BrokerPassword"] = "fixture-password",
                ["Services:Key"] = new string('x', 40),
                ["Jwt:Issuer"] = "composition-tests",
                ["Jwt:Audience"] = "composition-tests",
                ["Jwt:PrivateKeyPem"] = key.ExportRSAPrivateKeyPem(),
                ["Workflow:KeyDirectory"] = null,
                ["SeedDemoUser"] = "false",
                ["DevelopmentAdmin:Email"] = null
            });
        });
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;

        Assert.IsType<MassTransitEventPublisher>(services.GetRequiredService<IEventPublisher>());
        Assert.IsType<SignalRAccessRevocationNotifier>(
            services.GetRequiredService<IAccessRevocationNotifier>());
        Assert.NotNull(services.GetRequiredService<IUserManagementService>());
        Assert.NotNull(services.GetRequiredService<IHubContext<UserAccessHub>>());
    }
}