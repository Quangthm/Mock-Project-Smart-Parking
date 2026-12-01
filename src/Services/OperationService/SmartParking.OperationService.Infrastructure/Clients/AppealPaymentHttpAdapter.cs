using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using PaymentErrorEnvelope = SmartParking.OperationService.Infrastructure.Reservations.PaymentErrorEnvelope;

namespace SmartParking.OperationService.Infrastructure.Clients;

public sealed class AppealPaymentHttpAdapter(
    HttpClient client,
    IConfiguration configuration) : IAppealPaymentClient
{
    private const string Issuer = "SmartParking.OperationService";
    private const string PaymentAudience = "SmartParking.PaymentService";
    private const string AppealRefundPermission = "appeal:refunds";

    public async Task<IReadOnlyList<SettledOrderForAppeal>> ListEligibleSettledOrdersAsync(
        Guid driverAccountId,
        CancellationToken ct = default)
    {
        using var request = CreateRequest(
            HttpMethod.Get,
            $"/internal/payments/accounts/{driverAccountId:D}/eligible-settled-orders",
            null);

        try
        {
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                if ((int)response.StatusCode is 401 or 403)
                    throw new ReservationGateException(503, "PAYMENT_SERVICE_AUTH_FAILED", "Payment service rejected the internal appeal lookup.");
                throw new ReservationGateException(503, "PAYMENT_SERVICE_UNAVAILABLE", "Payment service is unavailable for appeal lookup.");
            }

            var envelope = await response.Content.ReadFromJsonAsync<PaymentEnvelope<IReadOnlyList<SettledOrderWire>>>(cancellationToken: ct);
            if (envelope is null || !envelope.Success || envelope.Data is null)
                return [];

            return envelope.Data.Select(ToSettledOrder).ToArray();
        }
        catch (ReservationGateException)
        {
            throw;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException || (error is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new ReservationGateException(503, "PAYMENT_SERVICE_UNAVAILABLE", "Payment service is unavailable.");
        }
    }

    public async Task<AppealRefundCreationResult> RequestAppealRefundAsync(
        AppealRefundCreationRequest payload,
        CancellationToken ct = default)
    {
        using var request = CreateRequest(HttpMethod.Post, "/internal/appeal-refunds", payload);
        try
        {
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                if ((int)response.StatusCode < 500 && (int)response.StatusCode is not (401 or 403))
                {
                    PaymentErrorEnvelope? err = null;
                    try
                    {
                        err = await response.Content.ReadFromJsonAsync<PaymentErrorEnvelope>(cancellationToken: ct);
                    }
                    catch (JsonException) { }

                    throw new ReservationGateException(
                        (int)response.StatusCode,
                        err?.Code ?? "APPEAL_REFUND_REJECTED",
                        err?.Message ?? "Payment service rejected the appeal refund request.");
                }

                throw new ReservationGateException(503, "PAYMENT_SERVICE_UNAVAILABLE", "Payment service could not authorize the appeal refund.");
            }

            var envelope = await response.Content.ReadFromJsonAsync<PaymentEnvelope<AppealRefundResultWire>>(cancellationToken: ct);
            if (envelope is not { Success: true, Data: not null })
                throw new ReservationGateException(503, "OWNER_CONTRACT_INVALID", "Payment service returned an invalid refund response.");
            return ToRefundResult(envelope.Data);
        }
        catch (ReservationGateException)
        {
            throw;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException || (error is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new ReservationGateException(503, "PAYMENT_SERVICE_UNAVAILABLE", "Payment service is unavailable.");
        }
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, object? body)
    {
        var request = new HttpRequestMessage(method, path);
        var serviceKey = configuration["Services:Key"];
        if (!string.IsNullOrWhiteSpace(serviceKey))
        {
            request.Headers.TryAddWithoutValidation("X-Service-Key", serviceKey);
            request.Headers.TryAddWithoutValidation("X-Internal-Service-Key", serviceKey);
        }

        if (TryCreateServiceToken(out var jwt))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        if (body is not null)
            request.Content = JsonContent.Create(body);
        return request;
    }

    private bool TryCreateServiceToken(out string token)
    {
        token = string.Empty;
        if (!configuration.GetValue<bool>("ReservationIntegration:Enabled"))
            return false;

        var pem = configuration["ReservationIntegration:OperationsPrivateKeyPem"];
        if (configuration["ReservationIntegration:OperationsPrivateKeyPath"] is { Length: > 0 } privatePath)
            pem = File.ReadAllText(privatePath);
        if (string.IsNullOrWhiteSpace(pem))
            return false;

        try
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048)
                return false;

            var key = new RsaSecurityKey(rsa) { CryptoProviderFactory = new() { CacheSignatureProviders = false } };
            var now = DateTime.UtcNow;
            var jwt = new JwtSecurityToken(
                Issuer,
                PaymentAudience,
                [
                    new Claim("sub", Issuer),
                    new Claim("sender", Issuer),
                    new Claim("permission", AppealRefundPermission),
                    new Claim("role", "INTERNAL_SERVICE"),
                    new Claim("scope", "s2s"),
                    new Claim("jti", Guid.NewGuid().ToString("N"))
                ],
                now,
                now.AddMinutes(1),
                new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
            token = new JwtSecurityTokenHandler().WriteToken(jwt);
            return true;
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    private static SettledOrderForAppeal ToSettledOrder(SettledOrderWire wire) =>
        wire.OrderId == Guid.Empty || wire.TenantId == Guid.Empty
            ? throw new ReservationGateException(503, "OWNER_CONTRACT_INVALID", "Payment service returned an incomplete settled order record.")
            : new SettledOrderForAppeal(
                wire.OrderId,
                wire.TenantId,
                wire.SiteId,
                wire.SessionId,
                wire.CollectionId,
                wire.BaseParkingFee,
                wire.PenaltyFee,
                wire.PaidAmount,
                wire.RemainingRefundableAmount,
                string.IsNullOrWhiteSpace(wire.Currency) ? "VND" : wire.Currency.Trim(),
                wire.PaidAt,
                string.IsNullOrWhiteSpace(wire.OrderStatus) ? "PAID" : wire.OrderStatus.Trim());

    private static AppealRefundCreationResult ToRefundResult(AppealRefundResultWire wire) =>
        wire.RefundRequestId == Guid.Empty || wire.PaymentOrderId == Guid.Empty || string.IsNullOrWhiteSpace(wire.Status)
            ? throw new ReservationGateException(503, "OWNER_CONTRACT_INVALID", "Payment service returned an incomplete refund record.")
            : new AppealRefundCreationResult(
                wire.RefundRequestId,
                wire.PaymentOrderId,
                wire.Status.Trim(),
                wire.Amount,
                wire.CreatedAt,
                wire.IsReplayed);

    private sealed record PaymentEnvelope<T>(bool Success, T Data);

    private sealed record SettledOrderWire(
        Guid OrderId,
        Guid TenantId,
        Guid SiteId,
        Guid SessionId,
        Guid CollectionId,
        decimal BaseParkingFee,
        decimal PenaltyFee,
        decimal PaidAmount,
        decimal RemainingRefundableAmount,
        string? Currency,
        DateTimeOffset PaidAt,
        string? OrderStatus);

    private sealed record AppealRefundResultWire(
        Guid RefundRequestId,
        Guid PaymentOrderId,
        string? Status,
        decimal Amount,
        DateTimeOffset CreatedAt,
        bool IsReplayed = false);
}
