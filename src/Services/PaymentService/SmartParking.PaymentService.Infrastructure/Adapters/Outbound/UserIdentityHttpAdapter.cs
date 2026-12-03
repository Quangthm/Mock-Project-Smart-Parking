using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;

namespace SmartParking.PaymentService.Infrastructure.Adapters.Outbound;

/// <summary>
/// Best-effort adapter resolving an AccountId to its owning UserId and display name via UserService.
/// Failures never abort payment settlement or invoice reads.
/// </summary>
public sealed class UserIdentityHttpAdapter(
    HttpClient userClient,
    ILogger<UserIdentityHttpAdapter> logger,
    string? internalServiceKey = null) : IUserIdentityLookupPort
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<UserIdentityInfo?> GetByAccountIdAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        if (accountId == Guid.Empty)
        {
            return null;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"internal/accounts/{accountId:D}/identity");
            if (!string.IsNullOrWhiteSpace(internalServiceKey))
            {
                request.Headers.TryAddWithoutValidation("X-Service-Key", internalServiceKey);
            }

            using var response = await userClient.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "UserService identity lookup returned HTTP {StatusCode} for AccountId {AccountId}.",
                    (int)response.StatusCode,
                    accountId);
                return null;
            }

            var envelope = await response.Content.ReadFromJsonAsync<AccountIdentityEnvelope>(JsonOptions, cancellationToken);
            if (envelope?.Success != true || envelope.Data is null || envelope.Data.UserId == Guid.Empty)
            {
                return null;
            }

            var fullName = string.IsNullOrWhiteSpace(envelope.Data.FullName)
                ? null
                : envelope.Data.FullName.Trim();

            return new UserIdentityInfo(
                envelope.Data.AccountId == Guid.Empty ? accountId : envelope.Data.AccountId,
                envelope.Data.UserId,
                fullName,
                envelope.Data.RoleCode);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "UserService identity lookup failed for AccountId {AccountId}.", accountId);
            return null;
        }
    }

    private sealed record AccountIdentityEnvelope(bool Success, AccountIdentityData? Data);

    private sealed record AccountIdentityData(
        Guid AccountId,
        Guid UserId,
        string? FullName,
        string? RoleCode,
        string? AccountStatus);
}
