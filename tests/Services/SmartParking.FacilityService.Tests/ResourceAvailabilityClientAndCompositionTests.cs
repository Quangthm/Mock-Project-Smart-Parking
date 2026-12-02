using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SmartParking.FacilityService.API;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Availability;
using SmartParking.FacilityService.Application.Common.Security;
using SmartParking.FacilityService.Application.Usecases.Layout.Queries.GetOperationalLayout;
using SmartParking.FacilityService.Domain;
using SmartParking.FacilityService.Infrastructure.Availability;

namespace SmartParking.FacilityService.Tests;

public sealed class ResourceAvailabilityClientAndCompositionTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid SiteId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid ConfigVersion = Guid.Parse("66666666-6666-4666-8666-666666666666");
    private static readonly Guid Slot1 = Guid.Parse("44444444-4444-4444-8444-444444444444");
    private static readonly Guid Slot2 = Guid.Parse("55555555-5555-4555-8555-555555555555");
    private static readonly Guid FloorId = Guid.Parse("77777777-7777-4777-8777-777777777777");
    private static readonly Guid ZoneId = Guid.Parse("88888888-8888-4888-8888-888888888888");
    private static readonly DateTimeOffset ObservedAt = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ReadAsync_CurrentFuturePointAndInterval_MatchExactPublishedWireAndCanonicalEndpoint()
    {
        var examples = LoadContractExamples();
        var currentExpectedReq = examples["privateCurrentRequest"]!;
        var futureExpectedReq = examples["privateFuturePointRequest"]!;
        var intervalExpectedReq = examples["privateIntervalRequest"]!;
        var currentExpectedRespJson = examples["privateCurrentResponse"]!.ToJsonString();

        var sentBodies = new List<JsonNode>();
        var requests = new List<HttpRequestMessage>();

        var handler = new RecordingHandler(async (req, ct) =>
        {
            requests.Add(req);
            var bodyText = await req.Content!.ReadAsStringAsync(ct);
            sentBodies.Add(JsonNode.Parse(bodyText)!);

            var mode = sentBodies[^1]["binding"]!["evaluation"]!["mode"]!.GetValue<string>();
            if (mode == "current")
                return JsonResponse(HttpStatusCode.OK, currentExpectedRespJson);

            if (mode == "futurePoint")
            {
                return JsonResponse(HttpStatusCode.OK, BuildResponseJson(
                    futureExpectedReq["binding"]!.DeepClone(),
                    g: new { quality = "exact", exact = 1, minimum = 1 },
                    w: new { quality = "unknown", exact = (int?)null, minimum = (int?)null },
                    b: new { quality = "inapplicable", exact = (int?)null, minimum = (int?)null },
                    resources:
                    [
                        new
                        {
                            slotId = Slot2,
                            actuallyOccupied = (bool?)null,
                            occupiedAtTarget = (bool?)null,
                            calculation = (object?)null
                        }
                    ]));
            }

            return JsonResponse(HttpStatusCode.OK, BuildResponseJson(
                intervalExpectedReq["binding"]!.DeepClone(),
                g: new { quality = "exact", exact = 1, minimum = 1 },
                w: new { quality = "inapplicable", exact = (int?)null, minimum = (int?)null },
                b: new { quality = "lowerBound", exact = (int?)null, minimum = 0 },
                resources:
                [
                    new
                    {
                        slotId = Slot2,
                        actuallyOccupied = (bool?)null,
                        occupiedAtTarget = (bool?)null,
                        calculation = new
                        {
                            commercialCommitment = false,
                            unpaidCommitment = false,
                            advanceProtection = false,
                            effectiveAllocation = false,
                            fixedBackup = false,
                            eligibleAtPoint = true,
                            overlay = "UNRESERVED",
                            generallyAvailable = true,
                            intervalCompatible = true
                        }
                    }
                ]));
        });

        using var rsa = RSA.Create(2048);
        using var signer = new RsaFacilityDiscoveryTokenSigner(rsa);
        var client = CreateClient(handler, signer);

        var currentRequest = new ResourceAvailabilityReadRequest(
            new ResourceAvailabilityBinding(
                TenantId, SiteId, ConfigVersion,
                "fixture-model-content-v1", "fixture-registered-mapping-v1",
                "CAR", ResourceAvailabilityEvaluation.Current()),
            ObservedAt,
            new RegisteredAvailabilityPopulation(true, false,
            [
                new RegisteredAvailabilityResource(Slot1, false, null, false),
                new RegisteredAvailabilityResource(Slot2, true, null, false)
            ]),
            new VisibleAvailabilityPopulation(true,
            [
                new VisibleAvailabilityResource(Slot1, "CAR", false, false),
                new VisibleAvailabilityResource(Slot2, "CAR", true, false)
            ]));

        var futureRequest = new ResourceAvailabilityReadRequest(
            currentRequest.Binding with
            {
                Evaluation = ResourceAvailabilityEvaluation.FuturePoint(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero))
            },
            ObservedAt,
            new RegisteredAvailabilityPopulation(true, false, [new RegisteredAvailabilityResource(Slot2, true, null, false)]),
            new VisibleAvailabilityPopulation(true, [new VisibleAvailabilityResource(Slot2, "CAR", true, false)]));

        var intervalRequest = new ResourceAvailabilityReadRequest(
            currentRequest.Binding with
            {
                Evaluation = ResourceAvailabilityEvaluation.Interval(
                    new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero),
                    new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.Zero))
            },
            ObservedAt,
            new RegisteredAvailabilityPopulation(true, true, [new RegisteredAvailabilityResource(Slot2, true, true, false)]),
            new VisibleAvailabilityPopulation(true, [new VisibleAvailabilityResource(Slot2, "CAR", true, false)]));

        var currentResult = await client.ReadAsync(currentRequest, CancellationToken.None);
        var futureResult = await client.ReadAsync(futureRequest, CancellationToken.None);
        var intervalResult = await client.ReadAsync(intervalRequest, CancellationToken.None);

        Assert.True(currentResult.IsSuccess);
        Assert.True(futureResult.IsSuccess);
        Assert.True(intervalResult.IsSuccess);

        Assert.True(JsonNode.DeepEquals(currentExpectedReq, sentBodies[0]));
        Assert.True(JsonNode.DeepEquals(futureExpectedReq, sentBodies[1]));
        Assert.True(JsonNode.DeepEquals(intervalExpectedReq, sentBodies[2]));

        Assert.All(requests, req =>
        {
            Assert.Equal(HttpMethod.Post, req.Method);
            Assert.Equal("/internal/discovery/v1/resource-availability:read", req.RequestUri!.PathAndQuery);
            Assert.Equal("application/json", req.Content!.Headers.ContentType!.MediaType);
            Assert.Empty(req.Content.Headers.ContentEncoding);
            Assert.False(req.Headers.Contains("X-Service-Key"));
            Assert.Equal("Bearer", req.Headers.Authorization!.Scheme);
        });

        Assert.Equal("evaluated", currentResult.Data!.Outcome);
        Assert.Equal(1, currentResult.Data.G.Exact);
        Assert.Equal(1, currentResult.Data.W.Exact);
        Assert.Equal("inapplicable", currentResult.Data.B.Quality);
        Assert.Equal("unknown", futureResult.Data!.W.Quality);
        Assert.Equal("lowerBound", intervalResult.Data!.B.Quality);
        Assert.Equal(0, intervalResult.Data.B.Minimum);
    }

    [Fact]
    public async Task ReadAsync_AcceptsSignedNegativeWAndRejectsInventedResponseFieldsOrDrift()
    {
        var binding = new ResourceAvailabilityBinding(
            TenantId, SiteId, ConfigVersion,
            "fixture-model-content-v1", "fixture-registered-mapping-v1",
            "CAR", ResourceAvailabilityEvaluation.Current());

        var req = new ResourceAvailabilityReadRequest(
            binding,
            ObservedAt,
            new RegisteredAvailabilityPopulation(true, false, [new RegisteredAvailabilityResource(Slot1, true, null, false)]),
            new VisibleAvailabilityPopulation(true, [new VisibleAvailabilityResource(Slot1, "CAR", true, false)]));

        using var rsa = RSA.Create(2048);
        using var signer = new RsaFacilityDiscoveryTokenSigner(rsa);

        var negativeWJson = BuildResponseJson(
            JsonSerializer.SerializeToNode(new
            {
                tenantId = TenantId,
                siteId = SiteId,
                configurationVersion = ConfigVersion,
                modelAssetRevision = "fixture-model-content-v1",
                registeredMappingRevision = "fixture-registered-mapping-v1",
                category = "CAR",
                evaluation = new { mode = "current" }
            })!,
            g: new { quality = "exact", exact = 1, minimum = 1 },
            w: new { quality = "lowerBound", exact = (int?)null, minimum = -2 },
            b: new { quality = "inapplicable", exact = (int?)null, minimum = (int?)null },
            resources: []);

        var negativeClient = CreateClient(new RecordingHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.OK, negativeWJson))), signer);
        var negativeResult = await negativeClient.ReadAsync(req, CancellationToken.None);
        Assert.True(negativeResult.IsSuccess);
        Assert.Equal("lowerBound", negativeResult.Data!.W.Quality);
        Assert.Null(negativeResult.Data.W.Exact);
        Assert.Equal(-2, negativeResult.Data.W.Minimum);

        var inventedMeasureFieldJson = negativeWJson.Replace("\"minimum\":-2", "\"minimum\":-2,\"minimumValue\":-2");
        var inventedClient = CreateClient(new RecordingHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.OK, inventedMeasureFieldJson))), signer);
        var inventedResult = await inventedClient.ReadAsync(req, CancellationToken.None);
        Assert.False(inventedResult.IsSuccess);
        Assert.Equal(ResourceAvailabilityErrorCode.DependencyUnavailable, inventedResult.ErrorCode);

        var driftedBindingJson = negativeWJson.Replace("fixture-model-content-v1", "other-model-v2");
        var driftClient = CreateClient(new RecordingHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.OK, driftedBindingJson))), signer);
        var driftResult = await driftClient.ReadAsync(req, CancellationToken.None);
        Assert.False(driftResult.IsSuccess);
        Assert.Equal(ResourceAvailabilityErrorCode.DependencyUnavailable, driftResult.ErrorCode);
    }

    [Theory]
    [InlineData(400, "VALIDATION_FAILED", "VALIDATION_FAILED")]
    [InlineData(401, "UNAUTHENTICATED", "UNAUTHENTICATED")]
    [InlineData(403, "FORBIDDEN", "FORBIDDEN")]
    [InlineData(413, "REQUEST_TOO_LARGE", "REQUEST_TOO_LARGE")]
    [InlineData(429, "RATE_LIMITED", "RATE_LIMITED")]
    [InlineData(503, "DEPENDENCY_UNAVAILABLE", "DEPENDENCY_UNAVAILABLE")]
    [InlineData(504, "DEPENDENCY_TIMEOUT", "DEPENDENCY_TIMEOUT")]
    [InlineData(400, "INVALID_REQUEST", "DEPENDENCY_UNAVAILABLE")]
    [InlineData(400, "UNSUPPORTED_MODE", "DEPENDENCY_UNAVAILABLE")]
    [InlineData(413, "PAYLOAD_TOO_LARGE", "DEPENDENCY_UNAVAILABLE")]
    public async Task ReadAsync_MapsExactApiErrorsAndRejectsInventedAliases(
        int status,
        string wireCode,
        string expectedCode)
    {
        using var rsa = RSA.Create(2048);
        using var signer = new RsaFacilityDiscoveryTokenSigner(rsa);
        var handler = new RecordingHandler((_, _) => Task.FromResult(JsonResponse(
            (HttpStatusCode)status,
            JsonSerializer.Serialize(new
            {
                success = false,
                code = wireCode,
                message = "error",
                errors = Array.Empty<object>(),
                traceId = "trace-1"
            }))));

        var client = CreateClient(handler, signer);
        var result = await client.ReadAsync(BuildSampleRequest(), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(expectedCode, result.ErrorCode);
    }

    [Fact]
    public async Task ReadAsync_Enforces2048UnionLimit768KiBCapAndZeroRetryTimeout()
    {
        using var rsa = RSA.Create(2048);
        using var signer = new RsaFacilityDiscoveryTokenSigner(rsa);

        var tooManyRegistered = Enumerable.Range(1, 2049)
            .Select(i => new RegisteredAvailabilityResource(
                Guid.Parse($"00000000-0000-4000-8000-{i:D12}"), true, null, false))
            .ToArray();
        var unionClient = CreateClient(
            new RecordingHandler((_, _) => throw new InvalidOperationException("Should fail before HTTP.")),
            signer);
        var tooLargeReq = BuildSampleRequest() with
        {
            Registered = new RegisteredAvailabilityPopulation(true, false, tooManyRegistered),
            Visible = new VisibleAvailabilityPopulation(true, [])
        };
        var unionResult = await unionClient.ReadAsync(tooLargeReq, CancellationToken.None);
        Assert.False(unionResult.IsSuccess);
        Assert.Equal(413, unionResult.StatusCode);
        Assert.Equal(ResourceAvailabilityErrorCode.RequestTooLarge, unionResult.ErrorCode);

        var oversizedResponse = new string('a', ResourceAvailabilityClient.MaxAllowedResponseBytes + 10);
        var oversizedHandler = new RecordingHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(oversizedResponse, Encoding.UTF8, "application/json")
        }));
        var oversizedClient = CreateClient(oversizedHandler, signer);
        var oversizedResult = await oversizedClient.ReadAsync(BuildSampleRequest(), CancellationToken.None);
        Assert.False(oversizedResult.IsSuccess);
        Assert.Equal(503, oversizedResult.StatusCode);
        Assert.Equal(ResourceAvailabilityErrorCode.DependencyUnavailable, oversizedResult.ErrorCode);

        var attemptCount = 0;
        var slowHandler = new RecordingHandler(async (_, ct) =>
        {
            attemptCount++;
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var timeoutClient = CreateClient(slowHandler, signer, timeoutMs: 50);
        var timeoutResult = await timeoutClient.ReadAsync(BuildSampleRequest(), CancellationToken.None);
        Assert.Equal(1, attemptCount);
        Assert.False(timeoutResult.IsSuccess);
        Assert.Equal(504, timeoutResult.StatusCode);
        Assert.Equal(ResourceAvailabilityErrorCode.DependencyTimeout, timeoutResult.ErrorCode);
    }

    [Fact]
    public async Task HandlerAndComposer_CloseDbBeforeHttpJoinBySlotIdAndRetireLocalMetricsForOperator()
    {
        var sequence = new List<string>();
        var readResult = BuildLayoutReadResult();
        var reader = new SequenceRecordingLayoutReader(readResult, sequence);

        var client = new SequenceRecordingAvailabilityClient(
            sequence,
            ResourceAvailabilityReadResult.Success(
                new ResourceAvailabilityData(
                    new ResourceAvailabilityBinding(
                        TenantId, SiteId, ConfigVersion,
                        "glb:sha256:model", "map:sha256:map",
                        "CAR", ResourceAvailabilityEvaluation.Current()),
                    true,
                    false,
                    true,
                    new ResourceAvailabilityMeasure("exact", 1, 1),
                    new ResourceAvailabilityMeasure("exact", 1, 1),
                    ResourceAvailabilityMeasure.Inapplicable,
                    [
                        new ResourceAvailabilitySlotResult(
                            Slot2,
                            false,
                            false,
                            new ResourceAvailabilityCalculation(false, false, false, false, false, true, "UNRESERVED", true, null)),
                        new ResourceAvailabilitySlotResult(
                            Slot1,
                            true,
                            true,
                            new ResourceAvailabilityCalculation(false, false, false, false, false, false, "UNRESERVED", false, null))
                    ],
                    "evaluated",
                    null),
                "trace-3b"));

        var handler = new GetOperationalLayoutQueryHandler(
            new StubCallerResolver(new LayoutCaller(LayoutCallerKind.Operator, Guid.NewGuid(), [TenantId], true)),
            reader,
            NullLogger<GetOperationalLayoutQueryHandler>.Instance,
            client,
            new FixedIdentityResolver("glb:sha256:model", "map:sha256:map"));

        var dto = await handler.Handle(
            new SmartParking.FacilityService.Application.Usecases.Layout.Queries.GetOperationalLayout.GetOperationalLayoutQuery(SiteId, null, null),
            CancellationToken.None);

        Assert.Equal(["db_read_closed", "http_call_3b"], sequence);
        Assert.Null(dto.Metrics.AvailableCarSlots);
        Assert.All(dto.Slots, slot => Assert.Null(slot.IsBookable));
        Assert.NotNull(dto.PrivateAvailability);
        Assert.Equal(1, dto.PrivateAvailability!.W.Exact);

        var slot1 = Assert.Single(dto.Slots, s => s.SlotId == Slot1);
        Assert.Equal(PhysicalState.OCCUPIED, slot1.PhysicalState);
        Assert.True(slot1.Availability!.ActuallyOccupied);

        var slot2 = Assert.Single(dto.Slots, s => s.SlotId == Slot2);
        Assert.Equal(PhysicalState.AVAILABLE, slot2.PhysicalState);
        Assert.False(slot2.Availability!.ActuallyOccupied);
        Assert.True(slot2.Availability.Calculation!.GenerallyAvailable);

        var json = JsonSerializer.Serialize(dto, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        Assert.DoesNotContain("\"availableCarSlots\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"isBookable\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Endpoint_When3bFailsOrDrifts_ReturnsNoStoreAndNeutralUnknownGeometryWithoutFallback()
    {
        var failingClient = new SequenceRecordingAvailabilityClient(
            [],
            ResourceAvailabilityReadResult.Failure(504, ResourceAvailabilityErrorCode.DependencyTimeout, "Timed out"));

        using var factory = new PrivateLayoutApiFactory(
            new StubCallerResolver(new LayoutCaller(LayoutCallerKind.Operator, Guid.NewGuid(), [TenantId], true)),
            new SequenceRecordingLayoutReader(BuildLayoutReadResult(), []),
            failingClient,
            new FixedIdentityResolver("glb:sha256:model", "map:sha256:map"));
        using var http = factory.CreateClient();

        using var response = await http.GetAsync($"/api/parking-lots/{SiteId}/operational-layout");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store, no-cache, must-revalidate", response.Headers.NonValidated["Cache-Control"].ToString());
        Assert.Equal("Authorization", response.Headers.NonValidated["Vary"].ToString());

        var root = await response.Content.ReadFromJsonAsync<JsonElement>();
        var data = root.GetProperty("data");
        Assert.False(data.GetProperty("metrics").TryGetProperty("availableCarSlots", out _));
        Assert.Equal("degraded", data.GetProperty("privateAvailability").GetProperty("outcome").GetString());
        Assert.Equal("DEPENDENCY_TIMEOUT", data.GetProperty("privateAvailability").GetProperty("reason").GetString());
        Assert.Equal("unknown", data.GetProperty("privateAvailability").GetProperty("w").GetProperty("quality").GetString());

        var slots = data.GetProperty("slots").EnumerateArray().ToArray();
        Assert.Equal(2, slots.Length);
        Assert.All(slots, slot =>
        {
            Assert.Equal("UNKNOWN", slot.GetProperty("physicalState").GetString());
            Assert.False(slot.TryGetProperty("isBookable", out _));
        });
    }

    [Fact]
    public async Task Composer_WhenViewGenerationDrifts_FailsClosedToNeutralUnknown()
    {
        var readResult = BuildLayoutReadResult();
        var binding = new ResourceAvailabilityBinding(
            TenantId, SiteId, ConfigVersion,
            "glb:sha256:model", "map:sha256:map",
            "CAR", ResourceAvailabilityEvaluation.Current());

        var composed = OperationalLayoutPrivateAvailabilityComposer.Compose(
            readResult.Layout,
            binding,
            expectedViewGeneration: "gen-2",
            actualViewGeneration: "gen-1",
            ResourceAvailabilityReadResult.Success(
                new ResourceAvailabilityData(
                    binding, true, false, true,
                    new ResourceAvailabilityMeasure("exact", 1, 1),
                    new ResourceAvailabilityMeasure("exact", 1, 1),
                    ResourceAvailabilityMeasure.Inapplicable,
                    [],
                    "evaluated",
                    null),
                "trace-drift"));

        Assert.Null(composed.Metrics.AvailableCarSlots);
        Assert.Equal("degraded", composed.PrivateAvailability!.Outcome);
        Assert.Equal("VIEW_GENERATION_DRIFT", composed.PrivateAvailability.Reason);
        Assert.All(composed.Slots, slot =>
        {
            Assert.Equal(PhysicalState.UNKNOWN, slot.PhysicalState);
            Assert.Null(slot.IsBookable);
        });
    }

    private static ResourceAvailabilityClient CreateClient(
        HttpMessageHandler handler,
        IFacilityDiscoveryTokenSigner signer,
        int timeoutMs = 2000)
    {
        var options = Options.Create(new FacilityResourceAvailabilityOptions
        {
            Enabled = true,
            BaseAddress = "http://localhost:5055/",
            TimeoutMilliseconds = timeoutMs,
            MaxResponseBytes = ResourceAvailabilityClient.MaxAllowedResponseBytes
        });
        return new ResourceAvailabilityClient(
            new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5055/") },
            signer,
            options);
    }

    private static ResourceAvailabilityReadRequest BuildSampleRequest() =>
        new(
            new ResourceAvailabilityBinding(
                TenantId, SiteId, ConfigVersion,
                "fixture-model-content-v1", "fixture-registered-mapping-v1",
                "CAR", ResourceAvailabilityEvaluation.Current()),
            ObservedAt,
            new RegisteredAvailabilityPopulation(true, false, [new RegisteredAvailabilityResource(Slot1, true, null, false)]),
            new VisibleAvailabilityPopulation(true, [new VisibleAvailabilityResource(Slot1, "CAR", true, false)]));

    private static OperationalLayoutReadResult BuildLayoutReadResult()
    {
        var slot1 = new SlotVisualStateDto(
            Slot1, "CarParkingSpace_001", FloorId, "Floor_G", "Zone_A", "Row_01",
            VehicleType.CAR, SlotType.STANDARD, PhysicalState.AVAILABLE, ReservationState.UNRESERVED,
            null, false, true, null, null, null, ObservedAt);
        var slot2 = new SlotVisualStateDto(
            Slot2, "CarParkingSpace_002", FloorId, "Floor_G", "Zone_A", "Row_01",
            VehicleType.CAR, SlotType.STANDARD, PhysicalState.OCCUPIED, ReservationState.RESERVED,
            null, false, false, null, null, null, ObservedAt);

        var snapshot = new OperationalLayoutStructuralSnapshot(
            TenantId,
            SiteId,
            ConfigVersion,
            "outdoor_parking_lot.glb",
            "outdoor",
            ObservedAt,
            true,
            [
                new RegisteredAvailabilityResource(Slot1, false, null, false),
                new RegisteredAvailabilityResource(Slot2, true, null, false)
            ],
            true,
            [
                new VisibleAvailabilityResource(Slot1, "CAR", false, false),
                new VisibleAvailabilityResource(Slot2, "CAR", true, false)
            ],
            [
                new RegisteredSlotMappingEntry(Slot1, "CarParkingSpace_001", "CarParkingSpace_001"),
                new RegisteredSlotMappingEntry(Slot2, "CarParkingSpace_002", "CarParkingSpace_002")
            ]);

        var layout = new OperationalLayoutProjectionDto(
            SiteId,
            "SITE_01",
            "Contract Site",
            OperationalLayoutContract.Version,
            ObservedAt,
            true,
            OperationalLayoutContract.StalenessThresholdSeconds,
            new LayoutMetricsDto(
                2,
                1,
                1,
                1,
                new MotorcycleCapacityDto(0, 0, 0),
                [new ZoneCapacityDto(ZoneId, "Zone_A", "Floor_G", "Zone A", 2, 1, 1, 1)]),
            [new FloorProjectionDto(FloorId, "Floor_G", "Ground", 1, 2)],
            [slot1, slot2],
            StructuralSnapshot: snapshot);

        return new OperationalLayoutReadResult(
            layout,
            1,
            new Dictionary<string, int>(StringComparer.Ordinal) { ["Zone_A"] = 1 });
    }

    private static string BuildResponseJson(
        JsonNode bindingNode,
        object g,
        object w,
        object b,
        object[] resources) =>
        JsonSerializer.Serialize(new
        {
            success = true,
            traceId = "example-trace",
            data = new
            {
                binding = bindingNode,
                pointComplete = true,
                stayComplete = false,
                visibleComplete = true,
                g,
                w,
                b,
                resources,
                outcome = "evaluated",
                reason = (string?)null
            }
        });

    private static JsonNode LoadContractExamples()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var reportCandidate = Path.Combine(
                dir.FullName,
                "Report",
                "SPARK-403-409-Contract-Review-2026-12-01",
                "08-Contract-Examples.json");
            if (File.Exists(reportCandidate))
                return JsonNode.Parse(File.ReadAllText(reportCandidate))!;
            dir = dir.Parent;
        }

        throw new FileNotFoundException("Could not locate 08-Contract-Examples.json.");
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }

    private sealed class SequenceRecordingLayoutReader(
        OperationalLayoutReadResult result,
        List<string> sequence) : IOperationalLayoutReader
    {
        public Task<OperationalLayoutReadResult> ReadAsync(
            LayoutReadScope scope,
            Guid siteId,
            VehicleType? vehicleType,
            string? floor,
            CancellationToken cancellationToken)
        {
            sequence.Add("db_read_closed");
            return Task.FromResult(result);
        }
    }

    private sealed class SequenceRecordingAvailabilityClient(
        List<string> sequence,
        ResourceAvailabilityReadResult result) : IResourceAvailabilityClient
    {
        public bool IsEnabled => true;

        public Task<ResourceAvailabilityReadResult> ReadAsync(
            ResourceAvailabilityReadRequest request,
            CancellationToken cancellationToken)
        {
            sequence.Add("http_call_3b");
            return Task.FromResult(result);
        }
    }

    private sealed class FixedIdentityResolver(string modelRev, string mapRev) : IModelMappingIdentityResolver
    {
        public ModelMappingIdentity? Resolve(ModelMappingIdentityInput input) => new(modelRev, mapRev);
    }

    private sealed class StubCallerResolver(LayoutCaller caller) : ILayoutCallerResolver
    {
        public Task<LayoutCaller> ResolveAsync(Guid siteId, CancellationToken ct) => Task.FromResult(caller);
    }

    private sealed class PrivateLayoutApiFactory(
        ILayoutCallerResolver resolver,
        IOperationalLayoutReader reader,
        IResourceAvailabilityClient availabilityClient,
        IModelMappingIdentityResolver identityResolver) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Services:Key", "private-layout-api-factory-test-key-01");
            builder.UseSetting("Services:User", "http://localhost:1/");
            builder.UseSetting("Services:Reservation", "http://localhost:1/");
            builder.UseSetting(
                "ConnectionStrings:Parking",
                "Host=localhost;Port=1;Database=unused;Username=unused;Password=unused;Timeout=1;Pooling=false");

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ILayoutCallerResolver>();
                services.AddSingleton(resolver);
                services.RemoveAll<IOperationalLayoutReader>();
                services.AddSingleton(reader);
                services.RemoveAll<IResourceAvailabilityClient>();
                services.AddSingleton(availabilityClient);
                services.RemoveAll<IModelMappingIdentityResolver>();
                services.AddSingleton(identityResolver);

                var worker = services.FirstOrDefault(
                    d => string.Equals(d.ImplementationType?.Name, "StructureSynchronizationWorker", StringComparison.Ordinal));
                if (worker is not null)
                    services.Remove(worker);
            });
        }
    }
}
