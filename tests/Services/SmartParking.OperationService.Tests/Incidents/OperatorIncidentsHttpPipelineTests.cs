using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using SmartParking.Contracts.Audit;
using SmartParking.OperationService.API;
using SmartParking.OperationService.API.Controllers;
using SmartParking.OperationService.API.Middleware;
using SmartParking.OperationService.Application;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Incidents;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;

namespace SmartParking.OperationService.Tests.Incidents;

public sealed class OperatorIncidentsHttpPipelineTests
{
    private static readonly Guid OperatorUserId = Guid.Parse("11111111-0000-4000-8000-000000000010");
    private static readonly Guid TenantId = Guid.Parse("22222222-0000-4000-8000-000000000020");
    private static readonly Guid SiteId = Guid.Parse("33333333-0000-4000-8000-000000000030");
    private static readonly Guid OccupiedSlotId = Guid.Parse("44444444-0000-4000-8000-000000000040");
    private static readonly Guid UnknownSlotId = Guid.Parse("55555555-0000-4000-8000-000000000050");
    private static readonly Guid FreeSlotId = Guid.Parse("66666666-0000-4000-8000-000000000060");

    [Fact]
    public async Task HttpPipeline_CoversAuthIncidentsViolationsOverridesAndConflictRecoveryEndToEnd()
    {
        using var rsa = RSA.Create(2048);
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        var dbName = Guid.NewGuid().ToString("N");
        var now = DateTimeOffset.UtcNow;

        var reservation1 = CreateConfirmedReservation(OccupiedSlotId, "51A77777", now.AddHours(1), now.AddHours(3));
        var reservation2 = CreateConfirmedReservation(OccupiedSlotId, "51A88888", now.AddHours(4), now.AddHours(6));
        var occupyingSession = new ParkingSessionRow
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            SiteId = SiteId,
            CurrentSlotId = OccupiedSlotId,
            NormalizedPlate = "51A99999",
            VehicleType = "CAR",
            EntryTime = now.AddMinutes(-20),
            SessionStatus = "ACTIVE",
            Version = 1,
            CreatedAt = now.AddMinutes(-20)
        };
        var initialAllocation = new SlotAllocationRow
        {
            Id = Guid.NewGuid(),
            ReservationId = reservation1.Id,
            TenantId = TenantId,
            SiteId = SiteId,
            SlotId = OccupiedSlotId,
            AllocatedStartTime = reservation1.ExpectedStartTime,
            AllocatedEndTime = reservation1.ExpectedEndTime,
            AllocationStatus = "RESERVED",
            CreatedAt = now
        };

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Services:Key"] = "operation-service-test-key-at-least-32-chars"
        }).Build();

        using var host = await new HostBuilder().ConfigureWebHost(web => web.UseTestServer()
            .ConfigureServices(services =>
            {
                services.AddLogging();
                services.AddSingleton<IConfiguration>(config);
                services.AddRouting();
                services.AddHttpContextAccessor();
                services.AddDbContext<ReservationDbContext>(opts =>
                    opts.UseInMemoryDatabase(dbName)
                        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
                services.AddScoped<IOperationalIncidentRepository, OperationalIncidentRepository>();
                services.AddScoped<IViolationFindingRepository, ViolationFindingRepository>();
                services.AddScoped<ISlotOverrideAuditRepository, SlotOverrideAuditRepository>();
                services.AddScoped<IConflictRecoveryRepository, ConflictRecoveryRepository>();
                services.AddScoped<IConflictLookupRepository, ConflictLookupRepository>();
                services.AddScoped<ISlotAllocationRepository, SlotAllocationRepository>();
                services.AddScoped<IParkingSessionRepository, ParkingSessionRepository>();
                services.AddScoped<IReservationRepository, ReservationRepository>();
                services.AddScoped<IReservationAvailabilityRepository>(sp =>
                    IncidentTestProxy.Create<IReservationAvailabilityRepository>((_, _) => Task.CompletedTask));
                services.AddScoped<IOperationsConcurrency>(_ =>
                    IncidentTestProxy.Create<IOperationsConcurrency>((_, _) => Task.CompletedTask));
                services.AddScoped<IOperationsAuditPublisher>(_ =>
                    IncidentTestProxy.Create<IOperationsAuditPublisher>((_, _) => Task.CompletedTask));
                services.AddScoped<IUnitOfWork>(sp =>
                {
                    var db = sp.GetRequiredService<ReservationDbContext>();
                    var tx = IncidentTestProxy.Create<IUnitOfWorkTransaction>((_, _) => Task.CompletedTask);
                    return IncidentTestProxy.Create<IUnitOfWork>((name, _) => name switch
                    {
                        nameof(IUnitOfWork.BeginTransactionAsync) => Task.FromResult(tx),
                        nameof(IUnitOfWork.SaveChangesAsync) => db.SaveChangesAsync(),
                        _ => throw new NotSupportedException(name)
                    });
                });
                services.AddSingleton<IOperatorIdentityClient>(_ =>
                    IncidentTestProxy.Create<IOperatorIdentityClient>((_, args) =>
                    {
                        var requestedSite = (Guid)args[0]!;
                        return requestedSite == SiteId
                            ? Task.FromResult(new OperatorSiteScope(OperatorUserId, TenantId, SiteId))
                            : Task.FromException<OperatorSiteScope>(
                                new IncidentDomainException(403, "OPERATOR_LOT_UNASSIGNED", "Unassigned site."));
                    }));
                services.AddSingleton<ISiteSlotStatusReader>(_ =>
                    IncidentTestProxy.Create<ISiteSlotStatusReader>((_, _) =>
                        Task.FromResult<IReadOnlyList<SiteSlotSnapshot>>([
                            new SiteSlotSnapshot(OccupiedSlotId, "A-01", "CAR", "OCCUPIED", "RESERVED"),
                            new SiteSlotSnapshot(UnknownSlotId, "A-02", "CAR", "UNKNOWN", "UNRESERVED"),
                            new SiteSlotSnapshot(FreeSlotId, "A-03", "CAR", "AVAILABLE", "UNRESERVED")
                        ])));

                services.AddApplicationServices();
                services.AddSingleton(TimeProvider.System);
                services.AddScoped<ICurrentActor, HttpCurrentActor>();

                services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                    .AddJwtBearer(options =>
                    {
                        using var verifyRsa = RSA.Create();
                        verifyRsa.ImportFromPem(publicPem);
                        options.MapInboundClaims = false;
                        options.TokenValidationParameters = new TokenValidationParameters
                        {
                            ValidateIssuer = true,
                            ValidIssuer = "SmartParking.UserService",
                            ValidateAudience = true,
                            ValidAudience = "SmartParking",
                            ValidateIssuerSigningKey = true,
                            IssuerSigningKey = new RsaSecurityKey(verifyRsa.ExportParameters(false)),
                            ValidateLifetime = true,
                            NameClaimType = "sub",
                            RoleClaimType = "role"
                        };
                        options.Events = new JwtBearerEvents
                        {
                            OnChallenge = async context =>
                            {
                                context.HandleResponse();
                                await ApiErrors.WriteAsync(context.HttpContext, 401, "UNAUTHENTICATED",
                                    "Authentication is required.", ct: context.HttpContext.RequestAborted);
                            },
                            OnForbidden = async context =>
                            {
                                await ApiErrors.WriteAsync(context.HttpContext, 403, "FORBIDDEN",
                                    "Access is denied.", ct: context.HttpContext.RequestAborted);
                            }
                        };
                    });

                services.AddAuthorization();
                services.AddExceptionHandler<ReservationExceptionHandler>();
                ApiErrors.Configure(services);
                services.AddControllers().AddApplicationPart(typeof(OperatorIncidentsController).Assembly);
            })
            .Configure(app =>
            {
                app.UseRouting();
                ApiErrors.Use(app);
                app.UseAuthentication();
                app.UseAuthorization();
                app.UseEndpoints(endpoints => endpoints.MapControllers());
            }))
            .StartAsync();

        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ReservationDbContext>();
            db.Reservations.AddRange(reservation1, reservation2);
            db.ParkingSessions.Add(occupyingSession);
            db.SlotAllocations.Add(initialAllocation);
            await db.SaveChangesAsync();
        }

        var client = host.GetTestClient();

        // 1. Auth checks: 401 unauthenticated & 403 non-operator
        var unauth = await client.GetAsync($"/api/v1/sites/{SiteId}/incidents");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", IssueJwt(rsa, OperatorUserId, "owner"));
        var wrongRole = await client.GetAsync($"/api/v1/sites/{SiteId}/incidents");
        Assert.Equal(HttpStatusCode.Forbidden, wrongRole.StatusCode);

        // Switch to operator JWT
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", IssueJwt(rsa, OperatorUserId, "operator"));

        var unassigned = await client.GetAsync($"/api/v1/sites/{Guid.NewGuid()}/incidents");
        Assert.Equal(HttpStatusCode.Forbidden, unassigned.StatusCode);
        Assert.Equal("OPERATOR_LOT_UNASSIGNED", (await unassigned.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        // 2. Incidents POST -> 201, replay -> 200 + Idempotency-Replayed, transition -> 200
        var incKey = Guid.NewGuid().ToString("D");
        var incReq = new ReportOperationalIncidentRequest(
            IncidentType.WrongSlot, OccupiedSlotId, null, null, null, null,
            now.AddMinutes(-1), now, false, null, false, null, null,
            "HTTP simulated incident on A-01.");
        using var createMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/sites/{SiteId}/incidents")
        {
            Content = JsonContent.Create(incReq)
        };
        createMsg.Headers.Add("Idempotency-Key", incKey);
        var createResp = await client.SendAsync(createMsg);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var createdJson = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var incidentId = createdJson.GetProperty("data").GetProperty("id").GetGuid();

        using var replayMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/sites/{SiteId}/incidents")
        {
            Content = JsonContent.Create(incReq)
        };
        replayMsg.Headers.Add("Idempotency-Key", incKey);
        var replayResp = await client.SendAsync(replayMsg);
        Assert.Equal(HttpStatusCode.OK, replayResp.StatusCode);
        Assert.Equal("true", replayResp.Headers.GetValues("Idempotency-Replayed").Single());

        var reviewResp = await client.PatchAsJsonAsync($"/api/v1/sites/{SiteId}/incidents/{incidentId}/transition",
            new TransitionOperationalIncidentRequest(IncidentStatus.InReview, 1, null, "Reviewing", null, null, null, null));
        Assert.Equal(HttpStatusCode.OK, reviewResp.StatusCode);

        // 3. Violations POST + 422 evidence guard + 400 validation + 200 CONFIRMED
        var violResp = await client.PostAsJsonAsync($"/api/v1/sites/{SiteId}/violations",
            new ReportSuspectedViolationRequest(incidentId, null, null, OccupiedSlotId, FreeSlotId,
                ViolationCategory.WrongSlotParking, now, false, 0.96m, "Suspected wrong slot"));
        Assert.Equal(HttpStatusCode.Created, violResp.StatusCode);
        var violationId = (await violResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        var violInReview = await client.PatchAsJsonAsync($"/api/v1/sites/{SiteId}/violations/{violationId}/review",
            new ReviewViolationFindingRequest(ViolationStatus.InReview, 1, "Inspecting", null, null, null));
        Assert.Equal(HttpStatusCode.OK, violInReview.StatusCode);

        var violNoEvidence = await client.PatchAsJsonAsync($"/api/v1/sites/{SiteId}/violations/{violationId}/review",
            new ReviewViolationFindingRequest(ViolationStatus.Confirmed, 2, "LPR only",
                PermittedViolationConsequence.DocumentedCorrection, null, false));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, violNoEvidence.StatusCode);
        Assert.Equal("EVIDENCE_REQUIRED_FOR_CONFIRMATION",
            (await violNoEvidence.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var violConfirm = await client.PatchAsJsonAsync($"/api/v1/sites/{SiteId}/violations/{violationId}/review",
            new ReviewViolationFindingRequest(ViolationStatus.Confirmed, 2, "Confirmed with photo",
                PermittedViolationConsequence.DocumentedCorrection, null, true));
        Assert.Equal(HttpStatusCode.OK, violConfirm.StatusCode);

        // 4. Slot override -> 409 non-displacement on occupied, 200 on UNKNOWN_SLOT_RECOVERY
        var badOverride = await client.PostAsJsonAsync($"/api/v1/sites/{SiteId}/slot-overrides",
            new ExecuteManualSlotOverrideRequest(OccupiedSlotId, SlotOverrideCondition.AllocationConflict,
                "Cannot displace occupant", incidentId, null, null, null));
        Assert.Equal(HttpStatusCode.Conflict, badOverride.StatusCode);

        var okOverride = await client.PostAsJsonAsync($"/api/v1/sites/{SiteId}/slot-overrides",
            new ExecuteManualSlotOverrideRequest(UnknownSlotId, SlotOverrideCondition.UnknownSlotRecovery,
                "Verified free", incidentId, null, null, "AVAILABLE"));
        Assert.Equal(HttpStatusCode.OK, okOverride.StatusCode);

        // 5. Reservation conflicts GET -> 200 & POST conflict-recovery (ASSIGN_ALTERNATIVE + ESCALATE_FACILITY_FAILURE)
        var conflictsResp = await client.GetAsync($"/api/v1/sites/{SiteId}/reservation-conflicts");
        Assert.Equal(HttpStatusCode.OK, conflictsResp.StatusCode);
        var conflictsJson = await conflictsResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, conflictsJson.GetProperty("data").GetArrayLength());

        var assignAlt = await client.PostAsJsonAsync(
            $"/api/v1/sites/{SiteId}/reservations/{reservation1.Id}/conflict-recovery",
            new RecoverReservationConflictRequest(ConflictRecoveryAction.AssignAlternative, FreeSlotId, incidentId,
                reservation1.Version, "Moved claim to A-03 without displacing A-01."));
        Assert.Equal(HttpStatusCode.OK, assignAlt.StatusCode);
        var assignJson = await assignAlt.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ALLOCATED", assignJson.GetProperty("data").GetProperty("resultingReservationStatus").GetString());

        var escalate = await client.PostAsJsonAsync(
            $"/api/v1/sites/{SiteId}/reservations/{reservation2.Id}/conflict-recovery",
            new RecoverReservationConflictRequest(ConflictRecoveryAction.EscalateFacilityFailure, null, incidentId,
                reservation2.Version, "No compatible alternative slot remaining."));
        Assert.Equal(HttpStatusCode.OK, escalate.StatusCode);
        var escalateJson = await escalate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("CANCELLED", escalateJson.GetProperty("data").GetProperty("resultingReservationStatus").GetString());
    }

    private static ReservationRow CreateConfirmedReservation(Guid targetSlotId, string plate, DateTimeOffset start, DateTimeOffset end) =>
        ReservationRow.PrepareQuote(
            Guid.NewGuid(),
            Guid.NewGuid(),
            plate,
            TenantId,
            SiteId,
            targetSlotId,
            "PAYOS",
            start,
            end,
            end,
            DateTimeOffset.UtcNow,
            null,
            0m,
            0m,
            0m,
            "VND",
            "{}",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow.AddMinutes(10),
            "tariff-v1",
            "coverage-v1",
            false);

    private static string IssueJwt(RSA rsa, Guid userId, string role)
    {
        var credentials = new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256);
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer: "SmartParking.UserService",
            audience: "SmartParking",
            claims:
            [
                new Claim("sub", userId.ToString()),
                new Claim("account_id", userId.ToString()),
                new Claim("role", role)
            ],
            notBefore: now.AddMinutes(-1),
            expires: now.AddMinutes(15),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
