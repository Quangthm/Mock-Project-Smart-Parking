using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SmartParking.OperationService.Tests;

internal static class OperationsHttpTestInfrastructure
{
    internal static void Configure(WebApplicationBuilder builder)
    {
        using var rsa = RSA.Create(2048);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Services:Facility"] = "https://facility.invalid",
            ["Services:Payment"] = "https://payment.invalid",
            ["Discovery:MaxAgeSeconds"] = "60",
            ["Discovery:ClockSkewSeconds"] = "5",
            ["ReservationIntegration:OperationsPublicKeyPem"] = rsa.ExportSubjectPublicKeyInfoPem(),
            ["ReservationIntegration:OperationsPublicKeyPath"] = string.Empty,
            ["ReservationAdmission:BrokerUser"] = "fixture-operations",
            ["ReservationAdmission:BrokerPassword"] = "fixture-password"
        });
        builder.Host.ConfigureContainer<IServiceCollection>((_, services) =>
        {
            foreach (var worker in services.Where(d => d.ServiceType == typeof(IHostedService)
                && d.ImplementationType?.FullName != "Microsoft.AspNetCore.Hosting.GenericWebHostService").ToArray())
                services.Remove(worker);
        });
    }
}
