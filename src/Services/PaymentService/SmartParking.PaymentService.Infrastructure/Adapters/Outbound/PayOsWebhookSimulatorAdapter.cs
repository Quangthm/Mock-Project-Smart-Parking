using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.Integrations;
using SmartParking.PaymentService.Infrastructure.Options;
using SmartParking.PaymentService.Infrastructure.Services;

namespace SmartParking.PaymentService.Infrastructure.Adapters.Outbound;

public sealed class PayOsWebhookSimulatorAdapter : IPayOsWebhookSimulatorPort
{
    private const string DefaultDemoChecksumKey = "smartparking-local-demo-bypass-checksum-key";
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private readonly PayOsOptions _options;
    private readonly IPaymentIntegrationSettings? _settings;
    private readonly ICheckoutSigningBindings? _checkoutBindings;

    public PayOsWebhookSimulatorAdapter(
        IOptions<PayOsOptions> options,
        IPaymentIntegrationSettings? settings = null,
        ICheckoutSigningBindings? checkoutBindings = null)
    {
        _options = options.Value;
        _settings = settings;
        _checkoutBindings = checkoutBindings;
    }

    public SimulatedPayOsWebhookPayload BuildSignedSuccessWebhook(DemoPayOsWebhookRequest request)
    {
        var reference = $"DEMO-{request.OrderId:N}";
        var paymentLinkId = string.IsNullOrWhiteSpace(request.ExistingGatewayTransactionId)
            ? $"DEMO-LINK-{request.OrderId:N}"
            : request.ExistingGatewayTransactionId.Trim();

        var signingKey = ResolveAndBindSigningKey(request);

        var data = new Dictionary<string, object?>
        {
            ["orderCode"] = request.OrderCode,
            ["amount"] = request.AmountVnd,
            ["description"] = $"SP {request.OrderCode}",
            ["reference"] = reference,
            ["paymentLinkId"] = paymentLinkId,
            ["transactionDateTime"] = request.OccurredAt
                .ToOffset(VietnamOffset)
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            ["currency"] = "VND",
            ["code"] = "00",
            ["desc"] = "success"
        };

        var signature = PayOsSignatureService.CreateSignatureFromDictionary(
            data,
            signingKey);

        var rawPayload = JsonSerializer.Serialize(new
        {
            code = "00",
            desc = "success",
            success = true,
            data,
            signature
        });

        return new SimulatedPayOsWebhookPayload(rawPayload, signature);
    }

    private string ResolveAndBindSigningKey(DemoPayOsWebhookRequest request)
    {
        if (_checkoutBindings is not null)
        {
            var existingKey = _checkoutBindings.ReadChecksumKeyAsync(request.OrderCode, CancellationToken.None)
                .GetAwaiter().GetResult();
            if (!string.IsNullOrWhiteSpace(existingKey))
            {
                return existingKey;
            }
        }

        var snapshot = _settings?.GetCurrentSnapshot();
        var candidateKey = !string.IsNullOrWhiteSpace(snapshot?.ChecksumKey)
            ? snapshot.ChecksumKey!
            : !string.IsNullOrWhiteSpace(_options.ChecksumKey)
                ? _options.ChecksumKey
                : DefaultDemoChecksumKey;

        if (_checkoutBindings is not null)
        {
            var mode = snapshot?.Mode is "LIVE" or "SANDBOX" ? snapshot.Mode : "SANDBOX";
            var version = snapshot is { Version: > 0 } ? snapshot.Version : 1;
            var baseUrl = snapshot?.BaseUrl ?? _options.BaseUrl;
            var bindingSnapshot = new PaymentConfigurationSnapshot(
                Version: version,
                Mode: mode,
                BaseUrl: baseUrl,
                ClientId: snapshot?.ClientId ?? _options.ClientId,
                ApiKey: snapshot?.ApiKey ?? _options.ApiKey,
                ChecksumKey: candidateKey);

            _checkoutBindings.BindAsync(
                    request.OrderCode,
                    bindingSnapshot,
                    CancellationToken.None,
                    new CheckoutBindingProvenance("CHECKOUT", PaymentOrderId: request.OrderId))
                .GetAwaiter().GetResult();
        }

        return candidateKey;
    }
}
