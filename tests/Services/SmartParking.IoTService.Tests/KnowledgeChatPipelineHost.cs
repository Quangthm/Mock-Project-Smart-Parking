using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using SmartParking.IoTService.API;
using SmartParking.IoTService.API.Authentication;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;

namespace SmartParking.IoTService.Tests;

internal sealed class KnowledgeChatPipelineHost : IAsyncDisposable
{
    internal const string Conversations = "/api/assistant/conversations";
    private const string Issuer = "synthetic-user";
    private const string Audience = "synthetic-assistant";
    private readonly RSA key = RSA.Create(2048);
    private readonly AuthenticatedChatClock clock = new();
    private WebApplication? app;
    private HttpClient? client;

    internal Guid Account { get; } = Guid.NewGuid();
    internal GuestFaqTests.Store Settings { get; } = new();
    internal PublicKnowledge Knowledge { get; } = PartAFaqTests.Corpus();
    internal ChatMemoryStore ChatStore { get; }
    internal IServiceProvider Services => app!.Services;
    internal DateTimeOffset Now => clock.Now;
    // SPARK-273 TJ: moves the shared clock, e.g. past a provider cooldown.
    internal void Advance(TimeSpan span) => clock.Now += span;

    private KnowledgeChatPipelineHost() => ChatStore = new ChatMemoryStore(clock);

    internal static async Task<KnowledgeChatPipelineHost> Start(
        string role,
        HttpMessageHandler provider,
        string? pipeline = "llm",
        HttpMessageHandler? ownerRead = null,
        TimeSpan? attemptTimeout = null,
        FaqLlmOptions? llm = null,
        IReadOnlyDictionary<string, string?>? configuration = null,
        ILoggerProvider? logs = null)
    {
        var host = new KnowledgeChatPipelineHost();
        var settings = host.Settings;
        settings.State = settings.State with
        {
            Providers = [new("gemini", "synthetic-model", true, 1)],
            Keys = [new(Guid.NewGuid(), "gemini", "synthetic", true, 1, Guid.NewGuid(), host.clock.Now, null)]
        };
        try
        {
            host.app = AssistantGuestHost.Build(["--environment", "Production"], builder =>
            {
                builder.Configuration.Sources.Clear();
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Assistant:Guest:ReleaseEnabled"] = "true",
                    ["Assistant:Chat:ReleaseEnabled"] = "true",
                    ["Assistant:Reads:User:Enabled"] = (ownerRead is not null).ToString(),
                    ["Assistant:Reads:User:Origin"] = "https://synthetic-user.invalid"
                });
                if (pipeline is not null)
                    builder.Configuration["Assistant:Faq:Pipeline"] = pipeline;
                if (configuration is not null)
                    builder.Configuration.AddInMemoryCollection(configuration);

                if (logs is not null) builder.Logging.AddProvider(logs);
                builder.WebHost.UseTestServer();
                var services = builder.Services;
                services.AddAssistantAuthentication(Issuer, Audience, host.key.ExportSubjectPublicKeyInfoPem(), host.clock);
                services.AddAuthorization(options =>
                    options.AddPolicy("AssistantAdmin", policy => policy.RequireAuthenticatedUser().RequireRole("admin")));
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.AddSingleton<TimeProvider>(host.clock);
                services.AddSingleton<IChatStore>(host.ChatStore);
                services.AddSingleton<IAssistantManagementStore>(settings);
                services.AddSingleton<IPublicKnowledge>(new GuestFaqTests.Corpus { Value = host.Knowledge });
                services.AddSingleton(new ManagedDemoGenerator(settings, new GuestFaqTests.Protector(),
                    new FakeGuestAnswerFactory(), host.clock, NullLogger<ManagedDemoGenerator>.Instance,
                    attemptTimeout is null ? null : new ManagedFailoverOptions { AttemptTimeout = attemptTimeout.Value }));
                // The llm path has its own failover bounds; a short test timeout applies to both unless llm is given.
                if (llm is not null || attemptTimeout is not null)
                    services.AddSingleton(llm ?? new FaqLlmOptions { AttemptTimeout = attemptTimeout!.Value });
                UseTransport(services, "assistant-generation", provider);
                if (ownerRead is not null)
                {
                    UseTransport(services, "assistant-user-read", ownerRead);
                    UseTransport(services, "assistant-operations-read", ownerRead);
                    UseTransport(services, "assistant-parking-search", ownerRead);
                }
            });
            await host.app.StartAsync();
            host.client = host.app.GetTestClient();
            if (role != "guest")
                host.client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", host.Token(role));
            return host;
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    internal Task<HttpResponseMessage> PostConversation(string locale = "en") =>
        client!.PostAsJsonAsync(Conversations, new { clientConversationId = Guid.NewGuid(), locale });

    internal async Task<Guid> OpenConversation(string locale = "en") =>
        (await Data(await PostConversation(locale))).GetProperty("id").GetGuid();

    internal Task<HttpResponseMessage> PostGuest(string message) =>
        client!.PostAsJsonAsync("/api/assistant/guest/messages", new
        {
            requestId = Guid.NewGuid(),
            message,
            locale = "en",
            transcript = "guest-client-history-marker"
        });

    // SPARK-273 TI: a public FAQ request with an explicit Authorization header (or none) and optional extra body fields.
    internal Task<HttpResponseMessage> PostGuestWith(string message, string? bearer, object? extra = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["requestId"] = Guid.NewGuid(), ["message"] = message, ["locale"] = "auto"
        };
        if (extra is not null)
            foreach (var property in extra.GetType().GetProperties()) body[property.Name] = property.GetValue(extra);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/assistant/guest/messages") { Content = JsonContent.Create(body) };
        // Replaces the default header of a signed-in host: null sends no token at all.
        request.Headers.Authorization = bearer is null ? null : new AuthenticationHeaderValue("Bearer", bearer);
        return client!.SendAsync(request);
    }

    internal Task<HttpResponseMessage> PostChat(Guid conversation, string message, long revision, Guid? request = null, SearchOrigin? origin = null) =>
        client!.PostAsJsonAsync($"{Conversations}/{conversation}/messages",
            new { clientMessageId = request ?? Guid.NewGuid(), expectedRevision = revision, message, origin });

    internal Task<HttpResponseMessage> Get(string route) => client!.GetAsync(route);

    internal Task<HttpResponseMessage> Send(HttpRequestMessage request) => client!.SendAsync(request);

    internal static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        using (response)
        {
            var json = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, $"HTTP {(int)response.StatusCode}: {json}");
            using var document = JsonDocument.Parse(json);
            return document.RootElement.GetProperty("data").Clone();
        }
    }

    private static void UseTransport(IServiceCollection services, string name, HttpMessageHandler handler) =>
        services.PostConfigure<HttpClientFactoryOptions>(name, options =>
            options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = handler));

    private string Token(string role) => Token(role, clock.Now.AddMinutes(15), key);

    // A token for this host's issuer and audience. Another key or a past expiry makes it invalid.
    internal string Token(string role, DateTimeOffset expires, RSA? signer = null, string issuer = Issuer,
        string audience = Audience)
    {
        signer ??= key;
        var header = Base64UrlEncoder.Encode("""{"alg":"RS256","typ":"JWT"}""");
        var payload = Base64UrlEncoder.Encode(JsonSerializer.Serialize(new
        {
            iss = issuer,
            aud = audience,
            sub = Guid.NewGuid().ToString(),
            account_id = Account.ToString(),
            jti = Guid.NewGuid().ToString("N"),
            role,
            nbf = Math.Min(clock.Now.AddSeconds(-1).ToUnixTimeSeconds(), expires.AddSeconds(-60).ToUnixTimeSeconds()),
            exp = expires.ToUnixTimeSeconds()
        }));
        var unsigned = $"{header}.{payload}";
        var signature = signer.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{unsigned}.{Base64UrlEncoder.Encode(signature)}";
    }

    public async ValueTask DisposeAsync()
    {
        client?.Dispose();
        if (app is not null)
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
        key.Dispose();
    }
}
