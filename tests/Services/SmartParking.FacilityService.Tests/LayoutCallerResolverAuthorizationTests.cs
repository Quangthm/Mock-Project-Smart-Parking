using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Availability;
using SmartParking.FacilityService.Application.Common.Security;
using SmartParking.FacilityService.Application.Common.Synchronization;
using SmartParking.FacilityService.Application.Usecases.Gate.Commands.MarkOperationalBackup;
using SmartParking.FacilityService.Application.Usecases.Gate.Commands.ReleaseOperationalBackup;
using SmartParking.FacilityService.Application.Usecases.Layout.Queries.GetOperationalLayout;
using SmartParking.FacilityService.Domain;
using SmartParking.FacilityService.Infrastructure;

namespace SmartParking.FacilityService.Tests;

public sealed class LayoutCallerResolverAuthorizationTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid TenantId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid SiteId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid SlotId = Guid.Parse("44444444-4444-4444-8444-444444444444");
    private static readonly Guid FloorId = Guid.Parse("55555555-5555-4555-8555-555555555555");
    private static readonly Guid ZoneId = Guid.Parse("66666666-6666-4666-8666-666666666666");

    [Fact]
    public async Task AssignedOperator_UsesSiteScopeAndGrantsMonitoringAccess()
    {
        var requestedPaths = new List<string>();
        var userHandler = new RecordingHttpHandler(req =>
        {
            requestedPaths.Add(req.RequestUri!.PathAndQuery);
            return req.RequestUri.AbsolutePath switch
            {
                "/api/auth/me" => JsonResponse(HttpStatusCode.OK, new
                {
                    success = true,
                    data = new { userId = UserId, role = "Operator" }
                }),
                "/api/operators/site-scope" => JsonResponse(HttpStatusCode.OK, new
                {
                    userId = UserId,
                    tenantIds = new[] { TenantId }
                }),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound)
            };
        });

        var resolver = CreateResolver(userHandler, "Bearer operator-jwt");
        var caller = await resolver.ResolveAsync(SiteId, CancellationToken.None);

        Assert.Equal(LayoutCallerKind.Operator, caller.Kind);
        Assert.Equal(UserId, caller.UserId);
        Assert.True(caller.IsSiteTelemetryGranted);
        Assert.Equal([TenantId], caller.TenantIds);
        Assert.Contains("/api/auth/me", requestedPaths);
        Assert.Contains($"/api/operators/site-scope?siteId={SiteId}", requestedPaths);
        Assert.DoesNotContain(requestedPaths, p => p.Contains("slot-scope", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ForeignSiteOperator_IsDeniedPrivilegedMonitoringAndSkipsPrivateAvailability()
    {
        var userHandler = new RecordingHttpHandler(req => req.RequestUri!.AbsolutePath switch
        {
            "/api/auth/me" => JsonResponse(HttpStatusCode.OK, new
            {
                success = true,
                data = new { userId = UserId, role = "operator" }
            }),
            "/api/operators/site-scope" => new HttpResponseMessage(HttpStatusCode.Forbidden),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });

        var resolver = CreateResolver(userHandler, "Bearer foreign-operator-jwt");
        var caller = await resolver.ResolveAsync(SiteId, CancellationToken.None);

        Assert.Equal(LayoutCallerKind.Operator, caller.Kind);
        Assert.Equal(UserId, caller.UserId);
        Assert.False(caller.IsSiteTelemetryGranted);
        Assert.Empty(caller.TenantIds);

        var availabilityClient = new CountingResourceAvailabilityClient();
        var handler = new GetOperationalLayoutQueryHandler(
            resolver,
            new StubLayoutReader(BuildReadResult()),
            NullLogger<GetOperationalLayoutQueryHandler>.Instance,
            availabilityClient,
            new StubIdentityResolver());

        var dto = await handler.Handle(new GetOperationalLayoutQuery(SiteId, null, null), CancellationToken.None);

        Assert.Equal(0, availabilityClient.Calls);
        Assert.Null(dto.PrivateAvailability);
        Assert.Equal(ReservationState.RESERVED, dto.Slots[0].ReservationState);
    }

    [Fact]
    public async Task OperatorSiteClient_ThrowsForbiddenForForeignSite()
    {
        var userHandler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        var client = new OperatorSiteClient(
            new HttpClient(userHandler) { BaseAddress = new Uri("http://localhost:5035/") },
            ContextAccessor("Bearer operator-jwt"));

        var ex = await Assert.ThrowsAsync<StructureException>(() => client.ScopeAsync(SiteId, CancellationToken.None));
        Assert.Equal("FORBIDDEN", ex.Code);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "UNAUTHENTICATED")]
    [InlineData(HttpStatusCode.Forbidden, "UNAUTHENTICATED")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "IDENTITY_UNAVAILABLE")]
    public async Task RevokedInvalidOrUnavailableIdentity_FailsClosedOnAuthMe(
        HttpStatusCode statusCode,
        string expectedCode)
    {
        var userHandler = new RecordingHttpHandler(_ => new HttpResponseMessage(statusCode));
        var resolver = CreateResolver(userHandler, "Bearer bad-jwt");

        var ex = await Assert.ThrowsAsync<StructureException>(() => resolver.ResolveAsync(SiteId, CancellationToken.None));
        Assert.Equal(expectedCode, ex.Code);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "UNAUTHENTICATED")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "IDENTITY_UNAVAILABLE")]
    public async Task RevokedOrUnavailableOperatorScope_FailsClosed(
        HttpStatusCode scopeStatus,
        string expectedCode)
    {
        var userHandler = new RecordingHttpHandler(req => req.RequestUri!.AbsolutePath switch
        {
            "/api/auth/me" => JsonResponse(HttpStatusCode.OK, new
            {
                success = true,
                data = new { userId = UserId, role = "operator" }
            }),
            "/api/operators/site-scope" => new HttpResponseMessage(scopeStatus),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });

        var resolver = CreateResolver(userHandler, "Bearer operator-jwt");
        var ex = await Assert.ThrowsAsync<StructureException>(() => resolver.ResolveAsync(SiteId, CancellationToken.None));
        Assert.Equal(expectedCode, ex.Code);
    }

    [Fact]
    public async Task MismatchedOperatorUserId_FailsClosedAsIdentityUnavailable()
    {
        var otherUserId = Guid.Parse("99999999-9999-4999-8999-999999999999");
        var userHandler = new RecordingHttpHandler(req => req.RequestUri!.AbsolutePath switch
        {
            "/api/auth/me" => JsonResponse(HttpStatusCode.OK, new
            {
                success = true,
                data = new { userId = UserId, role = "operator" }
            }),
            "/api/operators/site-scope" => JsonResponse(HttpStatusCode.OK, new
            {
                userId = otherUserId,
                tenantIds = new[] { TenantId }
            }),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });

        var resolver = CreateResolver(userHandler, "Bearer operator-jwt");
        var ex = await Assert.ThrowsAsync<StructureException>(() => resolver.ResolveAsync(SiteId, CancellationToken.None));
        Assert.Equal("IDENTITY_UNAVAILABLE", ex.Code);
    }

    [Fact]
    public async Task AnonymousAndDriver_HaveNoPrivilegedMonitoringGrantAndZeroPrivateAvailabilityCalls()
    {
        var anonResolver = CreateResolver(new RecordingHttpHandler(_ => throw new InvalidOperationException()), null);
        var anon = await anonResolver.ResolveAsync(SiteId, CancellationToken.None);

        Assert.Equal(LayoutCallerKind.Anonymous, anon.Kind);
        Assert.False(anon.IsSiteTelemetryGranted);
        Assert.Empty(anon.TenantIds);

        var driverHandler = new RecordingHttpHandler(_ => JsonResponse(HttpStatusCode.OK, new
        {
            success = true,
            data = new { userId = UserId, role = "driver" }
        }));
        var driverResolver = CreateResolver(driverHandler, "Bearer driver-jwt");
        var driver = await driverResolver.ResolveAsync(SiteId, CancellationToken.None);

        Assert.Equal(LayoutCallerKind.Driver, driver.Kind);
        Assert.False(driver.IsSiteTelemetryGranted);
        Assert.Empty(driver.TenantIds);

        var availabilityClient = new CountingResourceAvailabilityClient();
        var queryHandler = new GetOperationalLayoutQueryHandler(
            driverResolver,
            new StubLayoutReader(BuildReadResult()),
            NullLogger<GetOperationalLayoutQueryHandler>.Instance,
            availabilityClient,
            new StubIdentityResolver());

        var dto = await queryHandler.Handle(new GetOperationalLayoutQuery(SiteId, null, null), CancellationToken.None);
        Assert.Equal(0, availabilityClient.Calls);
        Assert.Null(dto.PrivateAvailability);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("admin")]
    public async Task GenericOwnerAndAdmin_NeverReceiveSignedWOrCallPrivateAvailability(string role)
    {
        var userHandler = new RecordingHttpHandler(req => req.RequestUri!.AbsolutePath switch
        {
            "/api/auth/me" => JsonResponse(HttpStatusCode.OK, new
            {
                success = true,
                data = new { userId = UserId, role }
            }),
            "/api/auth/owner-scope" => JsonResponse(HttpStatusCode.OK, new
            {
                userId = UserId,
                tenantIds = new[] { TenantId }
            }),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });

        var resolver = CreateResolver(userHandler, "Bearer privileged-jwt");
        var availabilityClient = new CountingResourceAvailabilityClient();
        var queryHandler = new GetOperationalLayoutQueryHandler(
            resolver,
            new StubLayoutReader(BuildReadResult()),
            NullLogger<GetOperationalLayoutQueryHandler>.Instance,
            availabilityClient,
            new StubIdentityResolver());

        var dto = await queryHandler.Handle(new GetOperationalLayoutQuery(SiteId, null, null), CancellationToken.None);

        Assert.Equal(0, availabilityClient.Calls);
        Assert.Null(dto.PrivateAvailability);
        Assert.All(dto.Slots, slot => Assert.Null(slot.Availability));
    }

    [Fact]
    public async Task MutationWriteAuthorization_UsesSlotOperatorAuthorizerAndCurrentSiteScope()
    {
        var requestedPath = string.Empty;
        var handler = new RecordingHttpHandler(req =>
        {
            requestedPath = req.RequestUri!.PathAndQuery;
            return JsonResponse(HttpStatusCode.OK, new { userId = UserId, tenantIds = new[] { TenantId } });
        });

        var slotClient = new SlotOperatorClient(
            new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5035/") },
            ContextAccessor("Bearer assigned-operator-jwt"));

        var scope = await slotClient.ScopeAsync(SiteId, CancellationToken.None);
        Assert.Equal(UserId, scope.UserId);
        Assert.Equal(TenantId, scope.TenantId);
        Assert.Equal($"/api/operators/site-scope?siteId={SiteId}", requestedPath);

        Assert.Contains(
            typeof(MarkOperationalBackupCommandHandler).GetConstructors().Single().GetParameters(),
            p => p.ParameterType == typeof(ISlotOperatorAuthorizer));
        Assert.Contains(
            typeof(ReleaseOperationalBackupCommandHandler).GetConstructors().Single().GetParameters(),
            p => p.ParameterType == typeof(ISlotOperatorAuthorizer));
        Assert.Contains(
            typeof(StructureEditHandlers).GetConstructors().Single().GetParameters(),
            p => p.ParameterType == typeof(ISlotOperatorAuthorizer));
    }

    private static LayoutCallerResolver CreateResolver(HttpMessageHandler handler, string? bearer)
    {
        var accessor = ContextAccessor(bearer);
        var ownerClient = new OwnerIdentityClient(
            new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5035/") },
            accessor);
        var operatorSiteClient = new OperatorSiteClient(
            new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5035/") },
            accessor);

        return new LayoutCallerResolver(
            new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5035/") },
            accessor,
            ownerClient,
            operatorSiteClient);
    }

    private static IHttpContextAccessor ContextAccessor(string? bearer)
    {
        var context = new DefaultHttpContext();
        if (!string.IsNullOrWhiteSpace(bearer))
            context.Request.Headers.Authorization = bearer;
        return new HttpContextAccessor { HttpContext = context };
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object payload) =>
        new(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };

    private static OperationalLayoutReadResult BuildReadResult()
    {
        var now = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        var slot = new SlotVisualStateDto(
            SlotId,
            "CarParkingSpace_001",
            FloorId,
            "Floor_G",
            "Zone_A",
            "Row_01",
            VehicleType.CAR,
            SlotType.STANDARD,
            PhysicalState.AVAILABLE,
            ReservationState.BACKUP,
            null,
            false,
            false,
            null,
            null,
            null,
            now);

        var dto = new OperationalLayoutProjectionDto(
            SiteId,
            "SITE_01",
            "Test Site",
            OperationalLayoutContract.Version,
            now,
            true,
            OperationalLayoutContract.StalenessThresholdSeconds,
            new LayoutMetricsDto(
                1,
                0,
                0,
                1,
                new MotorcycleCapacityDto(0, 0, 0),
                [new ZoneCapacityDto(ZoneId, "Zone_A", "Floor_G", "Zone A", 1, 0, 0, 0)]),
            [new FloorProjectionDto(FloorId, "Floor_G", "Ground", 1, 1)],
            [slot]);

        return new OperationalLayoutReadResult(
            dto,
            1,
            new Dictionary<string, int>(StringComparer.Ordinal) { ["Zone_A"] = 1 });
    }

    private sealed class RecordingHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }

    private sealed class StubLayoutReader(OperationalLayoutReadResult result) : IOperationalLayoutReader
    {
        public Task<OperationalLayoutReadResult> ReadAsync(
            LayoutReadScope scope,
            Guid siteId,
            VehicleType? vehicleType,
            string? floor,
            CancellationToken cancellationToken) =>
            Task.FromResult(result);
    }

    private sealed class CountingResourceAvailabilityClient : IResourceAvailabilityClient
    {
        public int Calls { get; private set; }
        public bool IsEnabled => true;

        public Task<ResourceAvailabilityReadResult> ReadAsync(
            ResourceAvailabilityReadRequest request,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(ResourceAvailabilityReadResult.Failure(
                503,
                ResourceAvailabilityErrorCode.DependencyUnavailable,
                "Should not be called."));
        }
    }

    private sealed class StubIdentityResolver : IModelMappingIdentityResolver
    {
        public ModelMappingIdentity? Resolve(ModelMappingIdentityInput input) =>
            new("glb:sha256:test", "map:sha256:test");
    }
}
