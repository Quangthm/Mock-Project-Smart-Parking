using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SmartParking.FacilityService.Application.Availability;
using SmartParking.FacilityService.Application.DTOs;
using SmartParking.FacilityService.Domain;
using SmartParking.FacilityService.Infrastructure.Availability;
using Microsoft.Extensions.Options;

namespace SmartParking.FacilityService.Tests.Availability;

public sealed class PrivateAvailabilityRound2FixesTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid SiteId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid ConfigVersion = Guid.Parse("66666666-6666-4666-8666-666666666666");
    private static readonly Guid Slot1 = Guid.Parse("44444444-4444-4444-8444-444444444444");
    private static readonly Guid Slot2 = Guid.Parse("55555555-5555-4555-8555-555555555555");
    private static readonly Guid Slot3 = Guid.Parse("66666666-6666-4666-8666-666666666667");
    private static readonly Guid FloorId = Guid.Parse("77777777-7777-4777-8777-777777777777");
    private static readonly Guid ZoneId = Guid.Parse("88888888-8888-4888-8888-888888888888");
    private static readonly DateTimeOffset ObservedAt = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ResponseWithNullableCalculationFields_ParsesSuccessfullyWithout503()
    {
        var responseJson = JsonSerializer.Serialize(new
        {
            success = true,
            traceId = "trace-nullable-calc",
            data = new
            {
                binding = new
                {
                    tenantId = TenantId,
                    siteId = SiteId,
                    configurationVersion = ConfigVersion,
                    modelAssetRevision = "fixture-model-content-v1",
                    registeredMappingRevision = "fixture-registered-mapping-v1",
                    category = "CAR",
                    evaluation = new { mode = "current" }
                },
                pointComplete = false,
                stayComplete = false,
                visibleComplete = true,
                g = new { quality = "unknown", exact = (int?)null, minimum = (int?)null },
                w = new { quality = "unknown", exact = (int?)null, minimum = (int?)null },
                b = new { quality = "inapplicable", exact = (int?)null, minimum = (int?)null },
                resources = new[]
                {
                    new
                    {
                        slotId = Slot1,
                        actuallyOccupied = (bool?)null,
                        occupiedAtTarget = (bool?)null,
                        calculation = new
                        {
                            commercialCommitment = (bool?)null,
                            unpaidCommitment = (bool?)null,
                            advanceProtection = (bool?)null,
                            effectiveAllocation = (bool?)null,
                            fixedBackup = (bool?)null,
                            eligibleAtPoint = (bool?)null,
                            overlay = (string?)null,
                            generallyAvailable = (bool?)null,
                            intervalCompatible = (bool?)null
                        }
                    }
                },
                outcome = "degraded",
                reason = "CALCULATION_UNKNOWN"
            }
        });

        using var rsa = RSA.Create(2048);
        using var signer = new RsaFacilityDiscoveryTokenSigner(rsa);
        var client = CreateClient(
            new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
            })),
            signer);

        var result = await client.ReadAsync(BuildNullableRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        var slot = Assert.Single(result.Data!.Resources);
        Assert.NotNull(slot.Calculation);
        Assert.Null(slot.Calculation!.CommercialCommitment);
        Assert.Null(slot.Calculation.UnpaidCommitment);
        Assert.Null(slot.Calculation.AdvanceProtection);
        Assert.Null(slot.Calculation.EffectiveAllocation);
        Assert.Null(slot.Calculation.FixedBackup);
        Assert.Null(slot.Calculation.EligibleAtPoint);
        Assert.Null(slot.Calculation.Overlay);
        Assert.Null(slot.Calculation.GenerallyAvailable);
        Assert.Null(slot.Calculation.IntervalCompatible);

        var badTypeJson = responseJson.Replace("\"commercialCommitment\":null", "\"commercialCommitment\":\"true\"");
        var badClient = CreateClient(
            new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(badTypeJson, Encoding.UTF8, "application/json")
            })),
            signer);
        var badResult = await badClient.ReadAsync(BuildNullableRequest(), CancellationToken.None);
        Assert.False(badResult.IsSuccess);
        Assert.Equal(503, badResult.StatusCode);
        Assert.Equal(ResourceAvailabilityErrorCode.DependencyUnavailable, badResult.ErrorCode);
    }

    [Fact]
    public async Task RequestWithUnknownNullableFlags_SerializesJsonNullsExplicitly()
    {
        string? capturedBody = null;
        var okJson = JsonSerializer.Serialize(new
        {
            success = true,
            traceId = "trace-null-req",
            data = new
            {
                binding = new
                {
                    tenantId = TenantId,
                    siteId = SiteId,
                    configurationVersion = ConfigVersion,
                    modelAssetRevision = "fixture-model-content-v1",
                    registeredMappingRevision = "fixture-registered-mapping-v1",
                    category = "CAR",
                    evaluation = new { mode = "current" }
                },
                pointComplete = false,
                stayComplete = false,
                visibleComplete = true,
                g = new { quality = "unknown", exact = (int?)null, minimum = (int?)null },
                w = new { quality = "unknown", exact = (int?)null, minimum = (int?)null },
                b = new { quality = "inapplicable", exact = (int?)null, minimum = (int?)null },
                resources = Array.Empty<object>(),
                outcome = "degraded",
                reason = "REGISTERED_INCOMPLETE"
            }
        });

        using var rsa = RSA.Create(2048);
        using var signer = new RsaFacilityDiscoveryTokenSigner(rsa);
        var client = CreateClient(
            new StubHandler(async (req, ct) =>
            {
                capturedBody = await req.Content!.ReadAsStringAsync(ct);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(okJson, Encoding.UTF8, "application/json")
                };
            }),
            signer);

        var result = await client.ReadAsync(BuildNullableRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(capturedBody);

        using var doc = JsonDocument.Parse(capturedBody!);
        var regSlot = doc.RootElement.GetProperty("registered").GetProperty("resources")[0];
        Assert.Equal(JsonValueKind.Null, regSlot.GetProperty("eligibleAtPoint").ValueKind);
        Assert.Equal(JsonValueKind.Null, regSlot.GetProperty("eligibleThroughoutStay").ValueKind);
        Assert.Equal(JsonValueKind.Null, regSlot.GetProperty("fixedBackup").ValueKind);

        var visSlot = doc.RootElement.GetProperty("visible").GetProperty("resources")[0];
        Assert.Equal(JsonValueKind.Null, visSlot.GetProperty("eligible").ValueKind);
        Assert.Equal(JsonValueKind.Null, visSlot.GetProperty("fixedBackup").ValueKind);
    }

    [Fact]
    public void StructuralSnapshotBuilder_EnforcesExclusiveCarIndependentBackupAndUnknownNullability()
    {
        var dualCategorySnapshot = OperationalLayoutStructuralSnapshotBuilder.Build(
            TenantId,
            SiteId,
            ConfigVersion,
            "outdoor_parking_lot.glb",
            "outdoor",
            ObservedAt,
            "ACTIVE",
            [
                new OperationalLayoutStructuralSlotFact(
                    Slot1,
                    "CarParkingSpace_001",
                    null,
                    "CAR",
                    PhysicalState.AVAILABLE,
                    ReservationState.BACKUP,
                    IsBlockedByOverlay: false,
                    IsVisible: true,
                    CompatibleVehicleTypes: new HashSet<string>(["CAR"])),
                new OperationalLayoutStructuralSlotFact(
                    Slot2,
                    "CarParkingSpace_002",
                    null,
                    "CAR",
                    PhysicalState.UNKNOWN,
                    ReservationState.UNRESERVED,
                    IsBlockedByOverlay: false,
                    IsVisible: true,
                    CompatibleVehicleTypes: new HashSet<string>(["CAR"])),
                new OperationalLayoutStructuralSlotFact(
                    Slot3,
                    "DualBay_003",
                    null,
                    "CAR",
                    PhysicalState.AVAILABLE,
                    ReservationState.UNRESERVED,
                    IsBlockedByOverlay: false,
                    IsVisible: true,
                    CompatibleVehicleTypes: new HashSet<string>(["CAR", "MOTORCYCLE"]))
            ]);

        Assert.False(dualCategorySnapshot.RegisteredPointComplete);
        Assert.False(dualCategorySnapshot.VisibleComplete);
        Assert.DoesNotContain(dualCategorySnapshot.RegisteredResources, r => r.SlotId == Slot3);

        var backupRegistered = Assert.Single(dualCategorySnapshot.RegisteredResources, r => r.SlotId == Slot1);
        Assert.True(backupRegistered.FixedBackup);
        Assert.True(backupRegistered.EligibleAtPoint);

        var unknownRegistered = Assert.Single(dualCategorySnapshot.RegisteredResources, r => r.SlotId == Slot2);
        Assert.False(unknownRegistered.FixedBackup);
        Assert.Null(unknownRegistered.EligibleAtPoint);

        var unknownVisible = Assert.Single(dualCategorySnapshot.VisibleResources, v => v.SlotId == Slot2);
        Assert.Null(unknownVisible.Eligible);

        var cleanSnapshot = OperationalLayoutStructuralSnapshotBuilder.Build(
            TenantId,
            SiteId,
            ConfigVersion,
            "outdoor_parking_lot.glb",
            "outdoor",
            ObservedAt,
            "ACTIVE",
            [
                new OperationalLayoutStructuralSlotFact(
                    Slot1,
                    "CarParkingSpace_001",
                    null,
                    "CAR",
                    PhysicalState.AVAILABLE,
                    ReservationState.BACKUP,
                    IsBlockedByOverlay: false,
                    IsVisible: true,
                    CompatibleVehicleTypes: new HashSet<string>(["CAR"])),
                new OperationalLayoutStructuralSlotFact(
                    Slot2,
                    "CarParkingSpace_002",
                    null,
                    "CAR",
                    PhysicalState.UNKNOWN,
                    ReservationState.UNRESERVED,
                    IsBlockedByOverlay: false,
                    IsVisible: true,
                    CompatibleVehicleTypes: new HashSet<string>(["CAR"]))
            ]);

        Assert.True(cleanSnapshot.RegisteredPointComplete);
        Assert.True(cleanSnapshot.VisibleComplete);
        Assert.Equal(2, cleanSnapshot.RegisteredResources.Count);
    }

    [Fact]
    public void Composer_WhenCalculationOverlayIsNull_DoesNotFabricateUnreservedOrAvailable()
    {
        var slot = new SlotVisualStateDto(
            Slot1, "CarParkingSpace_001", FloorId, "Floor_G", "Zone_A", "Row_01",
            VehicleType.CAR, SlotType.STANDARD, PhysicalState.AVAILABLE, ReservationState.RESERVED,
            null, false, true, null, null, null, ObservedAt);

        var layout = new OperationalLayoutProjectionDto(
            SiteId,
            "SITE_01",
            "Contract Site",
            OperationalLayoutContract.Version,
            ObservedAt,
            true,
            OperationalLayoutContract.StalenessThresholdSeconds,
            new LayoutMetricsDto(
                1, 0, 1, 0,
                new MotorcycleCapacityDto(0, 0, 0),
                [new ZoneCapacityDto(ZoneId, "Zone_A", "Floor_G", "Zone A", 1, 0, 1, 1)]),
            [new FloorProjectionDto(FloorId, "Floor_G", "Ground", 1, 1)],
            [slot]);

        var binding = new ResourceAvailabilityBinding(
            TenantId, SiteId, ConfigVersion,
            "glb:sha256:model", "map:sha256:map",
            "CAR", ResourceAvailabilityEvaluation.Current());

        var result = ResourceAvailabilityReadResult.Success(
            new ResourceAvailabilityData(
                binding,
                false,
                false,
                true,
                ResourceAvailabilityMeasure.Unknown,
                ResourceAvailabilityMeasure.Unknown,
                ResourceAvailabilityMeasure.Inapplicable,
                [
                    new ResourceAvailabilitySlotResult(
                        Slot1,
                        ActuallyOccupied: false,
                        OccupiedAtTarget: null,
                        Calculation: new ResourceAvailabilityCalculation(
                            null, null, null, null, null, null,
                            Overlay: null,
                            GenerallyAvailable: null,
                            IntervalCompatible: null))
                ],
                "degraded",
                "CALCULATION_UNKNOWN"),
            "trace-null-overlay");

        var composed = OperationalLayoutPrivateAvailabilityComposer.Compose(
            layout,
            binding,
            "gen-1",
            "gen-1",
            result);

        var composedSlot = Assert.Single(composed.Slots);
        Assert.Equal(ReservationState.RESERVED, composedSlot.ReservationState);
        Assert.NotEqual(ReservationState.UNRESERVED, composedSlot.ReservationState);
        Assert.Equal(PhysicalState.UNKNOWN, composedSlot.PhysicalState);
        Assert.Null(composedSlot.IsBookable);
        Assert.Null(composed.Metrics.AvailableCarSlots);
    }

    [Fact]
    public void ComposeUnknown_PreservesMaintenanceAndUnavailableWhileNeutralizingAvailableAndOccupied()
    {
        var slot4 = Guid.Parse("99999999-9999-4999-8999-999999999999");
        var operatorContext = JsonSerializer.SerializeToElement(new { sessionId = "stale-session" });
        var availability = new SlotPrivateAvailabilityDto(true, null, null);
        var layout = new OperationalLayoutProjectionDto(
            SiteId,
            "SITE_01",
            "Contract Site",
            OperationalLayoutContract.Version,
            ObservedAt,
            true,
            OperationalLayoutContract.StalenessThresholdSeconds,
            new LayoutMetricsDto(
                4, 0, 1, 0,
                new MotorcycleCapacityDto(0, 0, 0),
                [new ZoneCapacityDto(ZoneId, "Zone_A", "Floor_G", "Zone A", 4, 0, 1, 4)]),
            [new FloorProjectionDto(FloorId, "Floor_G", "Ground", 1, 4)],
            [
                new SlotVisualStateDto(
                    Slot1, "CarParkingSpace_001", FloorId, "Floor_G", "Zone_A", "Row_01",
                    VehicleType.CAR, SlotType.STANDARD, PhysicalState.MAINTENANCE, ReservationState.RESERVED,
                    SessionType.RESERVED, true, true, null, null, operatorContext, ObservedAt, availability),
                new SlotVisualStateDto(
                    Slot2, "CarParkingSpace_002", FloorId, "Floor_G", "Zone_A", "Row_01",
                    VehicleType.CAR, SlotType.STANDARD, PhysicalState.UNAVAILABLE, ReservationState.PROTECTED,
                    null, false, true, null, null, operatorContext, ObservedAt, availability),
                new SlotVisualStateDto(
                    Slot3, "CarParkingSpace_003", FloorId, "Floor_G", "Zone_A", "Row_01",
                    VehicleType.CAR, SlotType.STANDARD, PhysicalState.AVAILABLE, ReservationState.RESERVED,
                    null, false, true, null, null, operatorContext, ObservedAt, availability),
                new SlotVisualStateDto(
                    slot4, "CarParkingSpace_004", FloorId, "Floor_G", "Zone_A", "Row_01",
                    VehicleType.CAR, SlotType.STANDARD, PhysicalState.OCCUPIED, ReservationState.RESERVED,
                    SessionType.STANDARD, true, false, null, null, operatorContext, ObservedAt, availability)
            ]);
        var binding = new ResourceAvailabilityBinding(
            TenantId, SiteId, ConfigVersion,
            "glb:sha256:model", "map:sha256:map",
            "CAR", ResourceAvailabilityEvaluation.Current());

        var composed = OperationalLayoutPrivateAvailabilityComposer.ComposeUnknown(
            layout, binding, "gen-degraded", "DEPENDENCY_UNAVAILABLE");

        Assert.Equal(4, composed.Slots.Count);
        Assert.Equal(PhysicalState.MAINTENANCE, Assert.Single(composed.Slots, slot => slot.SlotId == Slot1).PhysicalState);
        Assert.Equal(PhysicalState.UNAVAILABLE, Assert.Single(composed.Slots, slot => slot.SlotId == Slot2).PhysicalState);
        Assert.Equal(PhysicalState.UNKNOWN, Assert.Single(composed.Slots, slot => slot.SlotId == Slot3).PhysicalState);
        Assert.Equal(PhysicalState.UNKNOWN, Assert.Single(composed.Slots, slot => slot.SlotId == slot4).PhysicalState);
        Assert.All(composed.Slots, slot =>
        {
            Assert.Equal(ReservationState.UNRESERVED, slot.ReservationState);
            Assert.Null(slot.SessionType);
            Assert.False(slot.IsEvCharging);
            Assert.Null(slot.IsBookable);
            Assert.Null(slot.OperatorContext);
            Assert.Null(slot.Availability);
        });
        Assert.Null(composed.Metrics.AvailableCarSlots);
        Assert.Equal("degraded", composed.PrivateAvailability?.Outcome);
    }

    private static ResourceAvailabilityReadRequest BuildNullableRequest() =>
        new(
            new ResourceAvailabilityBinding(
                TenantId, SiteId, ConfigVersion,
                "fixture-model-content-v1", "fixture-registered-mapping-v1",
                "CAR", ResourceAvailabilityEvaluation.Current()),
            ObservedAt,
            new RegisteredAvailabilityPopulation(false, false,
            [
                new RegisteredAvailabilityResource(Slot1, null, null, null)
            ]),
            new VisibleAvailabilityPopulation(true,
            [
                new VisibleAvailabilityResource(Slot1, "CAR", null, null)
            ]));

    private static ResourceAvailabilityClient CreateClient(
        HttpMessageHandler handler,
        IFacilityDiscoveryTokenSigner signer) =>
        new(
            new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5055/") },
            signer,
            Options.Create(new FacilityResourceAvailabilityOptions
            {
                Enabled = true,
                BaseAddress = "http://localhost:5055/",
                TimeoutMilliseconds = 2000,
                MaxResponseBytes = ResourceAvailabilityClient.MaxAllowedResponseBytes
            }));

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }
}
