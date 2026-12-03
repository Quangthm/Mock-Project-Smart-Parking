using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartParking.OperationService.API;
using SmartParking.OperationService.API.Middleware;
using SmartParking.OperationService.Application;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Tests.Cancellations;

public sealed class ReservationCancellationsHttpPipelineTests
{
    private sealed class RoleHeaderAuthentication(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Guid.TryParse(Request.Headers["Test-Account"], out var account))
                return Task.FromResult(AuthenticateResult.NoResult());
            var role = Request.Headers["Test-Role"].FirstOrDefault() ?? "driver";
            var identity = new ClaimsIdentity(
                [new("account_id", account.ToString()), new("sub", account.ToString()), new("role", role)],
                Scheme.Name, "sub", "role");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class StubCancellationDispatch :
        IRequestHandler<CheckCancellationEligibilityQuery, CancellationEligibilityView>,
        IRequestHandler<AdmitCancellationRequestCommand, CancellationReceipt>,
        IRequestHandler<ReadCancellationReceiptQuery, CancellationStatusView>
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Guid ReservationId { get; } = Guid.NewGuid();
        public Guid RequestId { get; } = Guid.NewGuid();
        public AdmitCancellationRequestCommand? LastAdmit { get; private set; }

        public Task<CancellationEligibilityView> Handle(CheckCancellationEligibilityQuery query, CancellationToken ct)
        {
            if (query.ReservationId != ReservationId)
                throw new ReservationGateException(404, "RESERVATION_NOT_FOUND", "Reservation was not found.");
            return Task.FromResult(new CancellationEligibilityView(
                ReservationId, "CONFIRMED", true, null, null, "VOLUNTARY",
                false, null, true, DateTimeOffset.UtcNow.AddHours(1),
                "Non-refundable deposit applies if cancelled within 15 minutes of reservation start time.",
                false, null));
        }

        public Task<CancellationReceipt> Handle(AdmitCancellationRequestCommand command, CancellationToken ct)
        {
            LastAdmit = command;
            return Task.FromResult(new CancellationReceipt(RequestId, command.ReservationId, "CHECKING", null, 3));
        }

        public Task<CancellationStatusView> Handle(ReadCancellationReceiptQuery query, CancellationToken ct) =>
            query.RequestId == RequestId
                ? Task.FromResult(new CancellationStatusView(
                    RequestId, ReservationId, "VOLUNTARY", "CANCELLED", "SUCCEEDED", null,
                    "VOLUNTARY", true, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, 3))
                : throw new ReservationGateException(404, "CANCELLATION_REQUEST_NOT_FOUND", "Not found.");
    }

    [Fact]
    public async Task EndpointsEnforceAuthRoleValidationAndReturn202WithLocation()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers().AddApplicationPart(typeof(OperationHost).Assembly);
        builder.Services.AddApplicationServices();
        builder.Services.AddExceptionHandler<ReservationExceptionHandler>();
        ApiErrors.Configure(builder.Services);
        builder.Services.AddAuthentication("test")
            .AddScheme<AuthenticationSchemeOptions, RoleHeaderAuthentication>("test", _ => { });
        var stub = new StubCancellationDispatch();
        builder.Services.AddSingleton<IRequestHandler<CheckCancellationEligibilityQuery, CancellationEligibilityView>>(stub);
        builder.Services.AddSingleton<IRequestHandler<AdmitCancellationRequestCommand, CancellationReceipt>>(stub);
        builder.Services.AddSingleton<IRequestHandler<ReadCancellationReceiptQuery, CancellationStatusView>>(stub);

        await using var host = builder.Build();
        ApiErrors.Use(host);
        host.UseAuthentication();
        host.UseAuthorization();
        host.MapControllers();
        await host.StartAsync();

        using var http = new HttpClient { BaseAddress = new Uri(host.Urls.Single()) };

        // Unauthenticated -> 401
        using var unauth = await http.GetAsync($"/api/me/reservations/{stub.ReservationId:D}/cancellation-eligibility");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        // Non-driver role -> 403
        http.DefaultRequestHeaders.Add("Test-Account", stub.AccountId.ToString());
        http.DefaultRequestHeaders.Add("Test-Role", "operator");
        using var forbidden = await http.GetAsync($"/api/me/reservations/{stub.ReservationId:D}/cancellation-eligibility");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // Driver role -> 200 Eligibility
        http.DefaultRequestHeaders.Remove("Test-Role");
        http.DefaultRequestHeaders.Add("Test-Role", "driver");
        using var elig = await http.GetAsync($"/api/me/reservations/{stub.ReservationId:D}/cancellation-eligibility");
        Assert.Equal(HttpStatusCode.OK, elig.StatusCode);

        // Missing Idempotency-Key -> 400
        using var missingKey = await http.PostAsJsonAsync($"/api/me/reservations/{stub.ReservationId:D}/cancel-requests", new { });
        Assert.Equal(HttpStatusCode.BadRequest, missingKey.StatusCode);

        // Invalid ReasonMode -> 400
        var key = Guid.NewGuid();
        http.DefaultRequestHeaders.Add("Idempotency-Key", key.ToString());
        using var badMode = await http.PostAsJsonAsync($"/api/me/reservations/{stub.ReservationId:D}/cancel-requests",
            new { reasonMode = "FREE_MONEY" });
        Assert.Equal(HttpStatusCode.BadRequest, badMode.StatusCode);

        // Valid POST with empty body -> 202 Accepted + Location header
        using var emptyContent = new StringContent(string.Empty, System.Text.Encoding.UTF8, "application/json");
        using var accepted = await http.PostAsync($"/api/me/reservations/{stub.ReservationId:D}/cancel-requests", emptyContent);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.Contains($"/api/cancellation-requests/{stub.RequestId:D}", accepted.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(key, stub.LastAdmit!.IdempotencyKey);

        // Read receipt -> 200 OK
        using var statusResp = await http.GetAsync($"/api/cancellation-requests/{stub.RequestId:D}");
        Assert.Equal(HttpStatusCode.OK, statusResp.StatusCode);
        var json = await statusResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("CANCELLED", json.GetProperty("data").GetProperty("state").GetString());
    }

    [Fact]
    public async Task AnonymousCancellationStatusRequiresDriverAuthentication()
    {
        await using var host = OperationHost.Build([], builder =>
        {
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Reservation"] = "Host=127.0.0.1;Port=1;Database=unused",
                ["Services:Key"] = "test-only-placeholder-key-for-isolated-host"
            });
            OperationsHttpTestInfrastructure.Configure(builder);
            builder.Configuration["JwtValidation:Issuer"] = "fixture-issuer";
            builder.Configuration["JwtValidation:Audience"] = "fixture-audience";
            builder.Configuration["JwtValidation:JwksUri"] = "https://user.invalid/jwks";
            builder.WebHost.UseUrls("http://127.0.0.1:0");
        });
        await host.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(host.Urls.Single()) };
        using var response = await http.GetAsync($"/api/cancellation-requests/{Guid.NewGuid():D}");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("UNAUTHENTICATED", payload.GetProperty("code").GetString());
    }
}
