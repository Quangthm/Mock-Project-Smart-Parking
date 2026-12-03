using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Passes;

namespace SmartParking.OperationService.Infrastructure.Passes;

public sealed class PassLatePaymentReconcilerClient(HttpClient client, IConfiguration configuration) : IPassLatePaymentReconciler
{
    private sealed record Envelope(bool Success, JsonElement? Data, string? ErrorCode);

    public async Task RequestRefundAsync(PassLatePayment payment, CancellationToken ct)
    {
        if (!configuration.GetValue<bool>("ReservationIntegration:Enabled") || client.BaseAddress is null ||
            client.BaseAddress.Scheme != Uri.UriSchemeHttps && !configuration.GetValue<bool>("ReservationIntegration:AllowHttp"))
            throw Unavailable();
        using var message = new HttpRequestMessage(HttpMethod.Post, "/internal/monthly-pass-reconciliations")
        {
            Content = JsonContent.Create(new
            {
                subscriptionId = payment.SubscriptionId,
                paymentOrderId = payment.PaymentOrderId,
                paymentTransactionId = payment.PaymentTransactionId,
                tenantId = payment.TenantId,
                siteId = payment.SiteId,
                accountId = payment.AccountId
            })
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateServiceToken());
        try
        {
            using var response = await client.SendAsync(message, ct);
            if (!response.IsSuccessStatusCode) throw Unavailable();
            var envelope = await response.Content.ReadFromJsonAsync<Envelope>(cancellationToken: ct);
            if (envelope is not { Success: true, Data: not null }) throw Unavailable();
        }
        catch (ReservationGateException) { throw; }
        catch (Exception error) when (error is HttpRequestException or JsonException or IOException ||
                                      error is OperationCanceledException && !ct.IsCancellationRequested)
        { throw Unavailable(); }
    }

    private string CreateServiceToken()
    {
        try
        {
            var pem = configuration["ReservationIntegration:OperationsPrivateKeyPem"];
            if (configuration["ReservationIntegration:OperationsPrivateKeyPath"] is { Length: > 0 } path) pem = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(pem)) throw Unavailable();
            using var rsa = RSA.Create();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw Unavailable();
            var now = DateTime.UtcNow;
            var token = new JwtSecurityToken("SmartParking.OperationService", "SmartParking.PaymentService",
                [new Claim("sub", "SmartParking.OperationService"), new Claim("sender", "SmartParking.OperationService"),
                 new Claim("permission", "pass:orders:reconcile-late-payment"), new Claim("role", "INTERNAL_SERVICE"),
                 new Claim("scope", "s2s"), new Claim("jti", Guid.NewGuid().ToString("N"))],
                now, now.AddSeconds(60), new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256));
            return new JwtSecurityTokenHandler().WriteToken(token);
        }
        catch (Exception error) when (error is CryptographicException or IOException or UnauthorizedAccessException or ArgumentException)
        { throw Unavailable(); }
    }

    private static ReservationGateException Unavailable() =>
        new(503, "PASS_PAYMENT_RECONCILIATION_UNAVAILABLE", "PaymentService could not record the late monthly pass refund request.");
}
