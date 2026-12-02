using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SmartParking.FacilityService.API.Controllers;
using SmartParking.FacilityService.Application.Discovery;
using SmartParking.FacilityService.Persistence;
using Xunit.Abstractions;

namespace SmartParking.FacilityService.Tests.Discovery;

public sealed class DiscoverySlotCandidatesV2bContractTests(ITestOutputHelper output)
{
    private const int MaxCandidatePayloadBytes = 512 * 1024;

    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }

    [Fact]
    public void WireSerialization_EmitsV2bShape_WithExplicitNullsAndWithoutCertificates()
    {
        var asOf = new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero);
        var siteId = Guid.Parse("22222222-2222-4222-8222-222222222222");
        var tenantId = Guid.Parse("11111111-1111-4111-8111-111111111111");
        var configVersion = Guid.Parse("66666666-6666-4666-8666-666666666666");
        var slot1 = Guid.Parse("44444444-4444-4444-8444-444444444444");
        var slot2 = Guid.Parse("55555555-5555-4555-8555-555555555555");

        var batch = new DiscoveryCandidateBatch(
            asOf,
            asOf,
            null,
            null,
            [
                new DiscoveryCandidateSite(
                    siteId,
                    tenantId,
                    configVersion,
                    RegisteredMembershipComplete: true,
                    [
                        new DiscoveryCandidateSlot(slot1, Eligible: false, FixedBackup: false),
                        new DiscoveryCandidateSlot(slot2, Eligible: null, FixedBackup: null)
                    ])
            ]);

        var json = JsonSerializer.Serialize(
            new { success = true, data = batch, traceId = "synthetic-candidate-current" },
            ApiJsonOptions);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal("synthetic-candidate-current", root.GetProperty("traceId").GetString());

        var data = root.GetProperty("data");
        Assert.Equal(asOf, data.GetProperty("asOf").GetDateTimeOffset());
        Assert.Equal(asOf, data.GetProperty("at").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("startAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, data.GetProperty("endAt").ValueKind);

        var site = Assert.Single(data.GetProperty("items").EnumerateArray());
        Assert.Equal(siteId, site.GetProperty("siteId").GetGuid());
        Assert.Equal(tenantId, site.GetProperty("tenantId").GetGuid());
        Assert.Equal(configVersion, site.GetProperty("configurationVersion").GetGuid());
        Assert.True(site.GetProperty("registeredMembershipComplete").GetBoolean());
        Assert.False(site.TryGetProperty("complete", out _));
        Assert.False(site.TryGetProperty("eligibilityValidFrom", out _));
        Assert.False(site.TryGetProperty("eligibilityValidUntil", out _));

        var slots = site.GetProperty("slots").EnumerateArray().ToArray();
        Assert.Equal(2, slots.Length);

        Assert.Equal(slot1, slots[0].GetProperty("slotId").GetGuid());
        Assert.False(slots[0].GetProperty("eligible").GetBoolean());
        Assert.False(slots[0].GetProperty("fixedBackup").GetBoolean());
        AssertNoLegacySlotFields(slots[0]);

        // Nullable fields must stay explicit JSON null, never omitted or collapsed to false.
        Assert.Equal(slot2, slots[1].GetProperty("slotId").GetGuid());
        Assert.True(slots[1].TryGetProperty("eligible", out var eligibleProp));
        Assert.Equal(JsonValueKind.Null, eligibleProp.ValueKind);
        Assert.True(slots[1].TryGetProperty("fixedBackup", out var backupProp));
        Assert.Equal(JsonValueKind.Null, backupProp.ValueKind);
        AssertNoLegacySlotFields(slots[1]);
    }

    [Fact]
    public void IntervalMode_PreservesOriginalStayAndBackupIndependence()
    {
        var asOf = new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero);
        var startAt = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        var endAt = new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.Zero);
        var siteId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var configVersion = Guid.NewGuid();
        var backupSlotId = Guid.NewGuid();
        var unknownBackupSlotId = Guid.NewGuid();

        var batch = new DiscoveryCandidateBatch(
            asOf,
            asOf,
            startAt,
            endAt,
            [
                new DiscoveryCandidateSite(
                    siteId,
                    tenantId,
                    configVersion,
                    RegisteredMembershipComplete: false,
                    [
                        new DiscoveryCandidateSlot(backupSlotId, Eligible: true, FixedBackup: true),
                        new DiscoveryCandidateSlot(unknownBackupSlotId, Eligible: false, FixedBackup: null)
                    ])
            ]);

        var json = JsonSerializer.Serialize(new { success = true, data = batch, traceId = "interval-trace" }, ApiJsonOptions);
        using var doc = JsonDocument.Parse(json);
        var data = doc.RootElement.GetProperty("data");

        Assert.Equal(asOf, data.GetProperty("asOf").GetDateTimeOffset());
        Assert.Equal(startAt, data.GetProperty("startAt").GetDateTimeOffset());
        Assert.Equal(endAt, data.GetProperty("endAt").GetDateTimeOffset());

        var site = Assert.Single(data.GetProperty("items").EnumerateArray());
        Assert.False(site.GetProperty("registeredMembershipComplete").GetBoolean());
        var slots = site.GetProperty("slots").EnumerateArray().ToArray();
        Assert.True(slots[0].GetProperty("eligible").GetBoolean());
        Assert.True(slots[0].GetProperty("fixedBackup").GetBoolean());
        Assert.False(slots[1].GetProperty("eligible").GetBoolean());
        Assert.Equal(JsonValueKind.Null, slots[1].GetProperty("fixedBackup").ValueKind);
    }

    [Fact]
    public async Task Controller_PreservesRouteAndEmitsV2bEnvelopeThroughMediator()
    {
        Assert.Equal("/internal/discovery/v1/slot-candidates:read", DiscoverySlotCandidatesController.RoutePath);

        var asOf = new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero);
        var siteId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var configVersion = Guid.NewGuid();
        var slotId = Guid.NewGuid();

        var expectedBatch = new DiscoveryCandidateBatch(
            asOf,
            asOf,
            null,
            null,
            [
                new DiscoveryCandidateSite(
                    siteId,
                    tenantId,
                    configVersion,
                    RegisteredMembershipComplete: true,
                    [new DiscoveryCandidateSlot(slotId, Eligible: true, FixedBackup: false)])
            ]);

        var controller = new DiscoverySlotCandidatesController(new StubMediator(expectedBatch))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { TraceIdentifier = "trace-v2b-controller" }
            }
        };

        var result = await controller.Read(
            new ReadDiscoverySlotCandidatesQuery([new DiscoverySiteRequest(siteId, configVersion)], "CAR", asOf, null, null),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var json = JsonSerializer.Serialize(ok.Value, ApiJsonOptions);
        using var doc = JsonDocument.Parse(json);

        Assert.True(doc.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("trace-v2b-controller", doc.RootElement.GetProperty("traceId").GetString());
        var site = Assert.Single(doc.RootElement.GetProperty("data").GetProperty("items").EnumerateArray());
        Assert.True(site.GetProperty("registeredMembershipComplete").GetBoolean());
        var slot = Assert.Single(site.GetProperty("slots").EnumerateArray());
        Assert.Equal(slotId, slot.GetProperty("slotId").GetGuid());
        Assert.True(slot.GetProperty("eligible").GetBoolean());
        Assert.False(slot.GetProperty("fixedBackup").GetBoolean());
    }

    [Fact]
    public void SlotEligibilitySql_IncludesExclusiveCarAndIndependentV2bEvidenceWithoutBreakingReservationOutcome()
    {
        var sqlType = typeof(DiscoverySlotCandidateReader).Assembly
            .GetType("SmartParking.FacilityService.Persistence.SlotEligibilitySql", throwOnError: true)!;
        var decision = (string)sqlType.GetField("Decision", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

        Assert.Contains("AS exclusive_car", decision, StringComparison.Ordinal);
        Assert.Contains("AS category_conflict", decision, StringComparison.Ordinal);
        Assert.Contains("AS structural_eligible", decision, StringComparison.Ordinal);
        Assert.Contains("AS fixed_backup", decision, StringComparison.Ordinal);
        Assert.Contains("AS outcome", decision, StringComparison.Ordinal);
        Assert.Contains("c.vehicle_type<>'CAR'", decision, StringComparison.Ordinal);
        Assert.Contains("s.supported_vehicle_type<>'CAR'", decision, StringComparison.Ordinal);
        Assert.Contains("s.physical_state='UNKNOWN'", decision, StringComparison.Ordinal);
        Assert.Contains("s.reservation_state='BACKUP'", decision, StringComparison.Ordinal);
    }

    [Fact]
    public void MaxBatch2048Slots_SerializedPayloadIsWithin512KiB_AcrossMultiSiteAndSingleSiteShapes()
    {
        var multiSiteBytes = MeasureEnvelopeBytes(siteCount: 16, slotsPerSite: 128);
        var singleSiteBytes = MeasureEnvelopeBytes(siteCount: 1, slotsPerSite: 2048);

        output.WriteLine($"2b_16x128_utf8_bytes={multiSiteBytes}; 2b_1x2048_utf8_bytes={singleSiteBytes}");
        Assert.InRange(multiSiteBytes, 1, MaxCandidatePayloadBytes);
        Assert.InRange(singleSiteBytes, 1, MaxCandidatePayloadBytes);
    }

    internal static int MeasureEnvelopeBytes(int siteCount, int slotsPerSite)
    {
        var asOf = new DateTimeOffset(2026, 12, 2, 5, 0, 0, TimeSpan.Zero);
        var startAt = asOf.AddHours(1);
        var endAt = asOf.AddHours(3);
        var items = new List<DiscoveryCandidateSite>(siteCount);

        for (var s = 0; s < siteCount; s++)
        {
            var slots = new List<DiscoveryCandidateSlot>(slotsPerSite);
            for (var i = 0; i < slotsPerSite; i++)
            {
                bool? eligible = (i % 3) switch
                {
                    0 => true,
                    1 => false,
                    _ => null
                };
                bool? fixedBackup = (i % 4) switch
                {
                    0 => false,
                    1 => true,
                    2 => false,
                    _ => null
                };
                slots.Add(new DiscoveryCandidateSlot(Guid.NewGuid(), eligible, fixedBackup));
            }

            items.Add(new DiscoveryCandidateSite(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                RegisteredMembershipComplete: s % 2 == 0,
                slots));
        }

        var batch = new DiscoveryCandidateBatch(asOf, asOf, startAt, endAt, items);
        var json = JsonSerializer.Serialize(
            new { success = true, data = batch, traceId = "0HN9R42S1Q9K2:00000001" },
            ApiJsonOptions);
        return Encoding.UTF8.GetByteCount(json);
    }

    private static void AssertNoLegacySlotFields(JsonElement slot)
    {
        Assert.False(slot.TryGetProperty("outcome", out _));
        Assert.False(slot.TryGetProperty("physicalState", out _));
        Assert.False(slot.TryGetProperty("slotUpdatedAt", out _));
        Assert.False(slot.TryGetProperty("eligibilityValidFrom", out _));
        Assert.False(slot.TryGetProperty("eligibilityValidUntil", out _));
    }

    private sealed class StubMediator(DiscoveryCandidateBatch batch) : IMediator
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
            => Task.FromResult((TResponse)(object)batch);

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest
            => throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default)
            => Task.FromResult<object?>(batch);

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task Publish(object notification, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default) where TNotification : INotification
            => throw new NotSupportedException();
    }
}
