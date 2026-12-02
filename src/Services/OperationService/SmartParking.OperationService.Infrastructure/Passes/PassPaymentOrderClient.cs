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

public sealed class PassPaymentOrderClient(HttpClient client, IConfiguration configuration) : IPassPaymentOrderOwner
{
    private sealed record Envelope(bool Success, PassPaymentOrderResult? Data, string? ErrorCode, string? Message);

    public async Task<PassPaymentOrderResult> CreateMonthlyPassOrderAsync(PassPaymentOrderRequest request, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/internal/monthly-pass-orders")
        {
            Content = JsonContent.Create(new
            {
                tenantId = request.TenantId,
                siteId = request.SiteId,
                subscriptionId = request.SubscriptionId,
                accountId = request.AccountId,
                licensePlate = request.LicensePlate,
                amount = request.DemoPurchase ? 2000m : request.Amount,
                currency = request.Currency,
                paymentHoldMinutes = request.PaymentHoldMinutes,
                demoPurchase = request.DemoPurchase,
                idempotencyKey = request.IdempotencyKey
            })
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateServiceToken());
        message.Headers.TryAddWithoutValidation("Idempotency-Key", request.IdempotencyKey);

        try
        {
            using var response = await client.SendAsync(message, ct);
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var envelope = document.RootElement.Deserialize<Envelope>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            if (!response.IsSuccessStatusCode || envelope is not { Success: true, Data: not null })
            {
                var status = (int)response.StatusCode;
                if (status is 401 or 403 or 404 or 409 or 422)
                    throw new ReservationGateException(status, envelope?.ErrorCode ?? "PAYMENT_ORDER_REJECTED",
                        "PaymentService rejected the monthly pass order.");
                throw Unavailable();
            }
            var result = envelope.Data;
            if (result.OrderId == Guid.Empty || result.Status != "PENDING" ||
                result.Amount != (request.DemoPurchase ? 2000m : request.Amount) ||
                result.ExpiresAt <= DateTimeOffset.UtcNow)
                throw Unavailable();
            return result;
        }
        catch (ReservationGateException) { throw; }
        catch (Exception error) when (error is HttpRequestException or JsonException or IOException ||
                                      error is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw Unavailable();
        }
    }

    private string CreateServiceToken()
    {
        if (!configuration.GetValue<bool>("ReservationIntegration:Enabled") || client.BaseAddress is null ||
            client.BaseAddress.Scheme != Uri.UriSchemeHttps && !configuration.GetValue<bool>("ReservationIntegration:AllowHttp"))
            throw Unavailable();
        try
        {
            var pem = configuration["ReservationIntegration:OperationsPrivateKeyPem"];
            if (configuration["ReservationIntegration:OperationsPrivateKeyPath"] is { Length: > 0 } path)
                pem = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(pem)) throw Unavailable();
            using var rsa = RSA.Create();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw Unavailable();
            var now = DateTime.UtcNow;
            var token = new JwtSecurityToken("SmartParking.OperationService", "SmartParking.PaymentService",
                [
                    new Claim("sub", "SmartParking.OperationService"),
                    new Claim("sender", "SmartParking.OperationService"),
                    new Claim("permission", "pass:orders:create"),
                    new Claim("role", "INTERNAL_SERVICE"),
                    new Claim("scope", "s2s"),
                    new Claim("jti", Guid.NewGuid().ToString("N"))
                ], now, now.AddSeconds(60),
                new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256));
            return new JwtSecurityTokenHandler().WriteToken(token);
        }
        catch (Exception error) when (error is CryptographicException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw Unavailable();
        }
    }

    private static ReservationGateException Unavailable() =>
        new(503, "PASS_PAYMENT_ORDER_UNAVAILABLE", "PaymentService could not create the monthly pass order.");
}
