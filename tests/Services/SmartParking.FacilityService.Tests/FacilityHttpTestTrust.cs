using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;

namespace SmartParking.FacilityService.Tests;

internal static class FacilityHttpTestTrust
{
    private static readonly string OperationsPublicKey = CreatePublicKey();

    internal static void Configure(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ReservationIntegration:OperationsPublicKeyPath", string.Empty);
        builder.UseSetting("ReservationIntegration:OperationsPublicKeyPem", OperationsPublicKey);
    }

    private static string CreatePublicKey()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportSubjectPublicKeyInfoPem();
    }
}
