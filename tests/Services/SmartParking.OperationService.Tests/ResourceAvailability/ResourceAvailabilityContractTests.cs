using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json.Nodes;
using SmartParking.OperationService.Domain.Reservations;
using Xunit.Abstractions;
using static SmartParking.OperationService.Tests.PrivateDiscovery.ResourceAvailabilityTestHost;
using static SmartParking.OperationService.Tests.PrivateDiscovery.ResourceAvailabilityHttpTests;

namespace SmartParking.OperationService.Tests.PrivateDiscovery;

public sealed class ResourceAvailabilityContractTests(ITestOutputHelper output)
{
    private static JsonArray Rows(JsonObject body, string name) => body[name]!["resources"]!.AsArray();
    private static void Keys(JsonNode? node, params string[] keys) =>
        Assert.Equal(keys.Order(StringComparer.Ordinal), node!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));

    private static async Task<JsonObject> Data(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var json = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
            Keys(json, "success", "traceId", "data");
            Assert.True((bool)json["success"]!);
            return json["data"]!.AsObject();
        }
    }

    private static void Measure(JsonNode? node, string quality, int? exact = null, int? minimum = null)
    {
        Keys(node, "quality", "exact", "minimum");
        Assert.Equal(quality, (string?)node!["quality"]);
        Assert.Equal(exact, (int?)node["exact"]);
        Assert.Equal(minimum, (int?)node["minimum"]);
    }

    [Fact]
    public async Task StrictJsonAndMembershipRejectBeforeRetrieval()
    {
        await using var host = await Start();
        async Task Reject(Action<JsonObject> change)
        {
            var body = Request();
            change(body);
            await Error(await host.Send(body), 400, "VALIDATION_FAILED");
        }
        await Reject(q => Rows(q, "registered")[0]!.AsObject().Remove("eligibleAtPoint"));
        await Reject(q => q["binding"]!["siteId"] = "bad");
        await Reject(q => q["binding"]!["configurationVersion"] = Guid.Empty);
        await Reject(q => q["binding"]!["category"] = "MOTORCYCLE");
        await Reject(q => q["binding"]!["modelAssetRevision"] = new string('x', 129));
        await Reject(q => q["binding"]!["evaluation"]!["endAt"] = At.UtcDateTime);
        await Reject(q => q["binding"]!["evaluation"]!["mode"] = "unsupported");
        await Reject(q => q["binding"]!["evaluation"] = new JsonObject { ["mode"] = "futurePoint" });
        await Reject(q => q["structuralObservedAt"] = "2026-12-01T09:00:00+01:00");
        await Reject(q => Rows(q, "registered").Add(Rows(q, "registered")[0]!.DeepClone()));
        await Reject(q => Rows(q, "visible").Add(Rows(q, "visible")[0]!.DeepClone()));
        await Reject(q => Rows(q, "visible")[0]!["fixedBackup"] = true);
        await Reject(q => Rows(q, "visible")[0]!["eligible"] = false);
        await Reject(q => Rows(q, "visible")[0]!["vehicleType"] = "MOTORCYCLE");
        await Reject(q => q["registered"]!["stayComplete"] = true);
        await Reject(q => Rows(q, "registered")[0]!["eligibleThroughoutStay"] = true);
        foreach (bool? eligible in new bool?[] { false, true, null })
            await Reject(q =>
            {
                Rows(q, "registered").RemoveAt(0);
                Rows(q, "visible")[0]!["eligible"] = eligible;
                Rows(q, "visible")[0]!["fixedBackup"] = eligible == true;
            });
        var duplicate = Request().ToJsonString().Replace("\"pointComplete\":true", "\"pointComplete\":false,\"pointComplete\":true");
        await Error(await host.SendRaw(duplicate, host.Token()), 400, "VALIDATION_FAILED");
        Assert.Equal(0, host.Calls);
        var partial = Request();
        Rows(partial, "visible")[0]!["fixedBackup"] = null;
        Rows(partial, "registered")[0]!["eligibleAtPoint"] = null;
        Assert.Equal(HttpStatusCode.OK, (await host.Send(partial)).StatusCode);
        Assert.Equal(1, host.Calls);
    }

    [Fact]
    public async Task ReaderMustReturnExactlyOneMatchingResult()
    {
        await using var host = await Start();
        foreach (var size in new[] { 0, 2 })
        {
            host.ResultCount = size;
            await Error(await host.Send(Request()), 503, "DEPENDENCY_UNAVAILABLE");
        }
        Assert.Equal(2, host.Calls);
    }

    [Fact]
    public async Task StrictMediaEncodingAndDepthFailBeforeFacts()
    {
        await using var host = await Start();
        var body = Request();
        foreach (var media in new[] { "text/plain", "application/json; charset=utf-16", "application/json" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Route);
            request.Headers.Authorization = new("Bearer", host.Token());
            request.Content = new StringContent(body.ToJsonString());
            request.Content.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse(media);
            if (media == "application/json") request.Content.Headers.ContentEncoding.Add("gzip");
            await Error(await host.Client.SendAsync(request), 400, "VALIDATION_FAILED");
        }
        await Error(await host.SendRaw(new string('[', 12) + "0" + new string(']', 12), host.Token()), 400, "VALIDATION_FAILED");
        Assert.Equal(0, host.Calls);
    }

    [Fact]
    public async Task UnionLimitCountsConsistentOverlapOnce()
    {
        await using var host = await Start();
        var max = Request(2048, false);
        Rows(max, "visible").RemoveAt(0);
        Rows(max, "visible").Add(new JsonObject { ["slotId"] = Slot(2049), ["vehicleType"] = "MOTORCYCLE", ["eligible"] = false, ["fixedBackup"] = false });
        await Error(await host.Send(max), 413, "REQUEST_TOO_LARGE");
        Assert.Equal(0, host.Calls);
        Rows(max, "visible").RemoveAt(2047);
        Assert.Equal(HttpStatusCode.OK, (await host.Send(max)).StatusCode);
        Assert.Equal(1, host.Calls);
    }

    [Theory]
    [InlineData("current")]
    [InlineData("futurePoint")]
    [InlineData("interval")]
    public async Task ModeBindingAndMeasuresUseOneReaderCall(string mode)
    {
        await using var host = await Start();
        var body = Request();
        var selection = new JsonObject { ["mode"] = mode };
        if (mode == "futurePoint") selection["targetAt"] = At.UtcDateTime;
        if (mode == "interval")
        {
            selection["startAt"] = At.AddHours(1).UtcDateTime;
            selection["endAt"] = At.AddHours(2).UtcDateTime;
            body["registered"]!["stayComplete"] = true;
            foreach (var row in Rows(body, "registered")) row!["eligibleThroughoutStay"] = true;
        }
        body["binding"]!["evaluation"] = selection;
        var data = await Data(await host.Send(body));
        Assert.Equal(1, host.Calls);
        Assert.Equal("CAR", host.LastCategory);
        Assert.Equal(At, host.LastScope!.FacilityObservedAt);
        Assert.Equal(mode == "futurePoint" ? At : (DateTimeOffset?)null, host.LastPoint);
        Assert.Equal(mode == "interval" ? new ReservationInterval(At.AddHours(1), At.AddHours(2)) : null, host.LastStay);
        Assert.True(JsonNode.DeepEquals(body["binding"], data["binding"]));
        Assert.Equal("evaluated", (string?)data["outcome"]);
        Measure(data["g"], "exact", 5, 5);
        if (mode == "interval") Measure(data["w"], "inapplicable");
        else Measure(data["w"], "exact", 5, 5);
        if (mode == "interval") Measure(data["b"], "exact", 5, 5);
        else Measure(data["b"], "inapplicable");
    }


    [Theory]
    [InlineData("negative", null)]
    [InlineData("minimum", "PARTIAL_EVIDENCE")]
    [InlineData("unknown", "PARTIAL_EVIDENCE")]
    [InlineData("registered", "REGISTERED_INCOMPLETE")]
    [InlineData("visible", "VISIBLE_INCOMPLETE")]
    [InlineData("invalid", null)]
    public async Task AvE2dPrivatePointQualitiesAndVisibility(string scenario, string? reason)
    {
        await using var host = await Start();
        var body = Request();
        body["binding"]!["evaluation"] = new JsonObject { ["mode"] = "futurePoint", ["targetAt"] = At.AddHours(1).UtcDateTime };
        var rows = Rows(body, "visible");
        var motorcycle = rows.Last()!.DeepClone();
        rows.Clear();
        rows.Add(motorcycle);
        if (scenario == "registered") body["registered"]!["pointComplete"] = false;
        if (scenario == "visible") body["visible"]!["complete"] = false;
        var w = scenario switch
        {
            "minimum" => AvailabilityMeasure.AtLeast(-1),
            "unknown" => AvailabilityMeasure.Unknown,
            "invalid" => AvailabilityMeasure.Inapplicable,
            _ => AvailabilityMeasure.Known(-1)
        };
        host.ChangeResult = r => r with { Calculation = r.Calculation! with { W = w } };
        using var response = await host.Send(body);
        Assert.Equal(1, host.Calls);
        if (scenario == "invalid")
        {
            await Error(response, 503, "DEPENDENCY_UNAVAILABLE");
            return;
        }
        var data = await Data(response);
        Assert.Equal(reason, (string?)data["reason"]);
        Assert.Equal(reason is null ? "evaluated" : "degraded", (string?)data["outcome"]);
        Measure(data["w"], scenario switch { "minimum" => "lowerBound", "unknown" => "unknown", _ => "exact" }, w.Exact, w.Minimum);
        var only = Assert.Single(data["resources"]!.AsArray())!;
        Assert.Equal(Slot(6), only["slotId"]!.GetValue<Guid>());
        Assert.Null(only["calculation"]);
        Assert.DoesNotContain(Slot(1).ToString(), data.ToJsonString());
    }

    [Fact]
    public async Task ViewAndRowPrivacyAreIndependentOfSiteMeasures()
    {
        await using var host = await Start();
        var body = Request();
        var resources = Rows(body, "visible");
        var first = resources[0]!;
        resources.RemoveAt(0);
        resources.Add(first);
        var data = await Data(await host.Send(body));
        Keys(data, "binding", "pointComplete", "stayComplete", "visibleComplete", "outcome", "reason", "g", "w", "b", "resources");
        Assert.True(JsonNode.DeepEquals(body["binding"], data["binding"]));
        var rows = data["resources"]!.AsArray();
        Assert.Equal(Enumerable.Range(1, 6).Select(i => Slot(i)), rows.Select(r => (Guid)r!["slotId"]!));
        foreach (var r in rows)
        {
            Keys(r, "slotId", "actuallyOccupied", "occupiedAtTarget", "calculation");
            if ((Guid)r!["slotId"]! == Slot(6)) Assert.Null(r["calculation"]);
            else Keys(r["calculation"], "commercialCommitment", "unpaidCommitment", "advanceProtection", "effectiveAllocation",
                "fixedBackup", "eligibleAtPoint", "overlay", "generallyAvailable", "intervalCompatible");
        }
        var only = resources.Single(r => (Guid)r!["slotId"]! == Slot(6))!.DeepClone();
        resources.Clear(); resources.Add(only);
        foreach (var occupied in new[] { true, false })
        {
            host.OccupiedMotorcycle = occupied;
            data = await Data(await host.Send(body));
            Measure(data["g"], "exact", 5, 5); Measure(data["w"], "exact", 5, 5);
            var row = Assert.Single(data["resources"]!.AsArray())!;
            Assert.Equal(occupied, (bool)row["actuallyOccupied"]!);
            Assert.Equal(occupied, (bool)row["occupiedAtTarget"]!);
            Assert.Null(row["calculation"]);
            Assert.DoesNotContain(Slot(1).ToString(), data.ToJsonString());
        }
    }

    [Fact]
    public async Task DegradedReasonsKeepIndependentFactsAndSignedMeasures()
    {
        await using var host = await Start();
        var body = Request();
        host.ChangeResult = r => r with { Calculation = r.Calculation! with
        {
            G = AvailabilityMeasure.AtLeast(0), W = AvailabilityMeasure.AtLeast(-2),
            OccupationObservations = [new(Slot(1), true, null)]
        } };
        var data = await Data(await host.Send(body));
        Assert.Equal("PARTIAL_EVIDENCE", (string?)data["reason"]);
        Measure(data["g"], "lowerBound", null, 0); Measure(data["w"], "lowerBound", null, -2);
        Assert.True((bool)data["resources"]![0]!["actuallyOccupied"]!);
        Assert.Null(data["resources"]![0]!["occupiedAtTarget"]);
        Assert.Null(data["resources"]![1]!["actuallyOccupied"]);
        host.ChangeResult = r => r with { Calculation = r.Calculation! with { G = AvailabilityMeasure.Known(0), W = AvailabilityMeasure.Known(-1) } };
        data = await Data(await host.Send(body));
        Measure(data["g"], "exact", 0, 0); Measure(data["w"], "exact", -1, -1);
        body["visible"]!["complete"] = false;
        Assert.Equal("VISIBLE_INCOMPLETE", (string?)(await Data(await host.Send(body)))["reason"]);
        body["registered"]!["pointComplete"] = false;
        Assert.Equal("REGISTERED_INCOMPLETE", (string?)(await Data(await host.Send(body)))["reason"]);
        host.ChangeResult = r => r with { Calculation = null };
        data = await Data(await host.Send(body));
        Assert.Equal("CALCULATION_UNKNOWN", (string?)data["reason"]);
        Measure(data["g"], "unknown"); Measure(data["w"], "unknown");
        Assert.Empty(data["resources"]!.AsArray());
        body["binding"]!["evaluation"] = new JsonObject { ["mode"] = "futurePoint", ["targetAt"] = At.AddSeconds(-1).UtcDateTime };
        Assert.Equal("TARGET_ELAPSED", (string?)(await Data(await host.Send(body)))["reason"]);
    }

    [Fact]
    public async Task InconsistentDependenciesAndSelectionBoundsFailClosed()
    {
        await using var host = await Start();
        var body = Request();
        foreach (var field in new[] { "tenant", "site", "version", "purpose", "selection", "unknownRow", "foreignObservation" })
        {
            host.ChangeResult = r => field switch
            {
                "tenant" => r with { TenantId = Guid.NewGuid() }, "site" => r with { SiteId = Guid.NewGuid() },
                "version" => r with { ConfigurationVersion = Guid.NewGuid() },
                "purpose" => r with { Calculation = r.Calculation! with { Target = r.Calculation.Target with { Purpose = AvailabilityEvaluationPurpose.Interval } } },
                "selection" => r with { Calculation = r.Calculation! with { Target = r.Calculation.Target with { TargetAt = At.AddDays(1) } } },
                "unknownRow" => r with { Calculation = r.Calculation! with { Resources = [r.Calculation.Resources[0] with { SlotId = Guid.NewGuid() }] } },
                _ => r with { Calculation = r.Calculation! with { OccupationObservations = [new(Guid.NewGuid(), true, true)] } }
            };
            await Error(await host.Send(body), 503, "DEPENDENCY_UNAVAILABLE");
        }
        host.ChangeResult = null;
        body["binding"]!["evaluation"] = new JsonObject { ["mode"] = "futurePoint", ["targetAt"] = At.AddDays(7).AddSeconds(1).UtcDateTime };
        await Error(await host.Send(body), 400, "VALIDATION_FAILED");
        Assert.Equal(8, host.Calls);
        body["binding"]!["evaluation"]!["targetAt"] = At.AddDays(8).UtcDateTime;
        await Error(await host.Send(body), 400, "VALIDATION_FAILED");
        body["binding"]!["evaluation"] = new JsonObject { ["mode"] = "interval", ["startAt"] = At.UtcDateTime, ["endAt"] = At.AddHours(25).UtcDateTime };
        await Error(await host.Send(body), 400, "VALIDATION_FAILED");
        Assert.Equal(8, host.Calls);
        host.BeforeResult = _ => throw new IOException("controlled failure");
        await Error(await host.Send(Request()), 503, "DEPENDENCY_UNAVAILABLE");
    }

    [Fact]
    public async Task RestrictedAndBackupRowsUseOperationsObservations()
    {
        await using var host = await Start();
        var body = Request(2, false);
        Rows(body, "registered")[0]!["eligibleAtPoint"] = false;
        Rows(body, "visible")[0]!["eligible"] = false;
        Rows(body, "registered")[1]!["fixedBackup"] = true;
        Rows(body, "visible")[1]!["fixedBackup"] = true;
        host.ChangeResult = r => r with { Calculation = r.Calculation! with { G = AvailabilityMeasure.Known(0), W = AvailabilityMeasure.Known(0),
            OccupationObservations = [new(Slot(1), true, true), new(Slot(2), true, true)],
            Resources = r.Calculation.Resources.Select(row => row with { GenerallyAvailable = false }).ToArray() } };
        var data = await Data(await host.Send(body));
        foreach (var row in data["resources"]!.AsArray())
        {
            Assert.True((bool)row!["actuallyOccupied"]!);
            Assert.True((bool)row["occupiedAtTarget"]!);
            Assert.False((bool)row["calculation"]!["generallyAvailable"]!);
        }
        Assert.False((bool)data["resources"]![0]!["calculation"]!["eligibleAtPoint"]!);
        Assert.True((bool)data["resources"]![1]!["calculation"]!["fixedBackup"]!);
    }

    [Fact]
    public async Task PreparationObservesRequestCancellationAndReleasesPermit()
    {
        await using var host = await Start();
        using var cancel = new CancellationTokenSource();
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.ChangeResult = result =>
        {
            var source = result.Calculation!.OccupationObservations;
            var observations = DispatchProxy.Create<IReadOnlyList<ResourceOccupationObservation>, CheckoutRealtimeTests.PortStub>();
            IEnumerable<ResourceOccupationObservation> Interrupt()
            {
                yield return source[0];
                reached.TrySetResult();
                cancel.Cancel();
                yield return source[1];
            }
            ((CheckoutRealtimeTests.PortStub)(object)observations).Call = name => name switch
            {
                "get_Count" => source.Count, "GetEnumerator" => Interrupt().GetEnumerator(), _ => throw new NotSupportedException()
            };
            return result with { Calculation = result.Calculation with { OccupationObservations = observations } };
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => host.Send(Request(), cancel.Token));
        Assert.True(reached.Task.IsCompletedSuccessfully);
        host.ChangeResult = null;
        Assert.Equal(HttpStatusCode.OK, (await host.Send(Request())).StatusCode);
    }

    [Fact]
    public async Task MeasuresMaximumSerializedPayloadAndRejectsOverflowBeforeSuccess()
    {
        var body = Request(2048, false);
        body["binding"]!["modelAssetRevision"] = new string('\uffff', 128);
        body["binding"]!["registeredMappingRevision"] = new string('\uffff', 128);
        body["binding"]!["evaluation"] = new JsonObject { ["mode"] = "interval", ["startAt"] = At.UtcDateTime, ["endAt"] = At.AddHours(24).UtcDateTime };
        body["registered"]!["stayComplete"] = true;
        foreach (var member in Rows(body, "registered")) member!["eligibleThroughoutStay"] = true;
        await using var host = await Start();
        host.FullRows = true;
        using var response = await host.Send(body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(bytes.Length, response.Content.Headers.ContentLength);
        Assert.InRange(bytes.Length, 1, 768 * 1024);
        var rows = JsonNode.Parse(bytes)!["data"]!["resources"]!.AsArray();
        Assert.Equal(2048, rows.Count);
        Assert.All(rows, r => { Assert.Equal("UNRESERVED", (string?)r!["calculation"]!["overlay"]); Assert.Null(r["calculation"]!["unpaidCommitment"]); });
        output.WriteLine($"Maximum-population mixed-null interval response: {bytes.Length} uncompressed UTF-8 bytes.");
        await using var capped = await Start(responseLimit: bytes.Length - 1);
        capped.FullRows = true;
        await Error(await capped.Send(body), 503, "DEPENDENCY_UNAVAILABLE");
        Assert.Equal(1, capped.Calls);
    }
}
