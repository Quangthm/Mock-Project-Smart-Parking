using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using SmartParking.OperationService.API;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;
using Xunit.Abstractions;
using static SmartParking.OperationService.Tests.PrivateDiscovery.ResourceAvailabilityTestHost;

namespace SmartParking.OperationService.Tests.PrivateDiscovery;

public sealed class ResourceAvailabilityPostgresTests(ITestOutputHelper output) : IAsyncLifetime
{
    private readonly Guid tenant = Guid.NewGuid();
    private readonly Guid site = Guid.NewGuid();
    private readonly RSA signer = RSA.Create(2048);
    private readonly string publicKey = Path.Combine(Path.GetTempPath(), $"spark272-3c-{Guid.NewGuid():N}.pem");
    private readonly ConcurrentQueue<DiscoveryBatchCommandObserver> observers = new();
    private Func<DbCommand, CancellationToken, Task> onSessions = (_, _) => Task.CompletedTask;
    private ReservationDbContext writer = null!;
    private WebApplication app = null!;
    private HttpClient client = null!;
    private DateTimeOffset at;
    private string connection = "";

    public async Task InitializeAsync()
    {
        var target = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SMARTPARK_QUOTE_TEST_DB"));
        Assert.Equal("127.0.0.1", target.Host);
        Assert.Matches("^spark272_3c_[0-9a-f]{12}$", target.Database!);
        target.ApplicationName = $"spark272-3c-{site:N}";
        connection = target.ConnectionString;
        writer = new(new DbContextOptionsBuilder<ReservationDbContext>().UseNpgsql(connection).Options);
        var identity = await writer.Database.SqlQueryRaw<string>(
            """SELECT current_database() || '/' || system_identifier::text AS "Value" FROM pg_control_system()""").SingleAsync();
        Assert.Equal(target.Database + "/" + Environment.GetEnvironmentVariable("SMARTPARK_3C_SYSTEM_ID"), identity);
        at = await DbTime();
        await File.WriteAllTextAsync(publicKey, signer.ExportSubjectPublicKeyInfoPem());
        app = OperationHost.Build(["--environment", "Testing"], builder =>
        {
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Services:Key"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                ["ConnectionStrings:Reservation"] = connection,
                ["Discovery:ResourceAvailability:Enabled"] = "true",
                ["Discovery:ResourceAvailability:FacilityPublicKeyPath"] = publicKey
            });
            builder.Logging.ClearProviders();
            builder.WebHost.UseTestServer();
            builder.Services.ConfigureDbContext<ReservationDbContext>(options =>
            {
                var observer = new DiscoveryBatchCommandObserver((cmd, ct) => onSessions(cmd, ct));
                observers.Enqueue(observer);
                options.AddInterceptors(observer);
            });
        });
        await app.StartAsync();
        client = app.GetTestClient();
        using var scope = app.Services.CreateScope();
        Assert.IsType<DiscoveryCapacityBatchReader>(scope.ServiceProvider.GetRequiredService<IDiscoveryCapacityBatchReader>());
    }

    public async Task DisposeAsync()
    {
        try
        {
            client?.Dispose();
            if (app is not null) await app.DisposeAsync();
            if (writer is not null) await writer.DisposeAsync();
            if (connection.Length > 0)
            {
                using var pool = new NpgsqlConnection(connection);
                NpgsqlConnection.ClearPool(pool);
            }
        }
        finally
        {
            signer.Dispose();
            File.Delete(publicKey);
        }
    }

    private Task<DateTimeOffset> DbTime() => writer.Database.SqlQueryRaw<DateTimeOffset>(
        """SELECT statement_timestamp() AS "Value" """).SingleAsync();

    private JsonObject Body(int cars = 5, bool motorcycle = false)
    {
        var body = Request(cars, motorcycle);
        body["binding"]!["tenantId"] = tenant;
        body["binding"]!["siteId"] = site;
        return body;
    }

    private static JsonArray Rows(JsonNode body, string population) => body[population]!["resources"]!.AsArray();
    private static JsonNode Row(JsonNode data, int slot) =>
        Assert.Single(data["resources"]!.AsArray(), r => r!["slotId"]!.GetValue<Guid>() == Slot(slot))!;

    private static void Only(JsonNode body, int slot)
    {
        var visible = Rows(body, "visible");
        var match = Assert.Single(visible, r => r!["slotId"]!.GetValue<Guid>() == Slot(slot))!.DeepClone();
        visible.Clear();
        visible.Add(match);
    }

    private string Token()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var claims = new JwtPayload { ["iss"] = Facility, ["sub"] = Facility, ["sender"] = Facility, ["aud"] = Operations,
            ["permission"] = Capability, ["tenantId"] = tenant.ToString(), ["siteId"] = site.ToString(),
            ["iat"] = now, ["exp"] = now + 60 };
        var key = new RsaSecurityKey(signer) { CryptoProviderFactory = new() { CacheSignatureProviders = false } };
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            new JwtHeader(new SigningCredentials(key, SecurityAlgorithms.RsaSha256)), claims));
    }

    private async Task<(HttpStatusCode Status, byte[] Bytes, int Input, double Ms)> Send(JsonObject body, CancellationToken ct = default)
    {
        body["structuralObservedAt"] = DateTime.UtcNow;
        var input = Encoding.UTF8.GetBytes(body.ToJsonString());
        using var message = new HttpRequestMessage(HttpMethod.Post, Route) { Content = new ByteArrayContent(input) };
        message.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/json; charset=utf-8");
        message.Headers.Authorization = new("Bearer", Token());
        var start = Stopwatch.GetTimestamp();
        using var response = await client.SendAsync(message, ct);
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        return (response.StatusCode, bytes, input.Length, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    private async Task<JsonNode> Data(JsonObject body)
    {
        var response = await Send(body);
        Assert.True(response.Status == HttpStatusCode.OK, $"{(int)response.Status} {Encoding.UTF8.GetString(response.Bytes)}");
        return JsonNode.Parse(response.Bytes)!["data"]!;
    }

    private static void Measure(JsonNode data, string name, string quality, int? value = null)
    {
        var measure = data[name]!;
        Assert.Equal(quality, (string?)measure["quality"]);
        Assert.Equal(quality == "exact" ? value : null, (int?)measure["exact"]);
        Assert.Equal(value, (int?)measure["minimum"]);
    }

    private ParkingSessionRow Visit(Guid? slot, string category = "CAR") => new()
    {
        Id = Guid.NewGuid(), TenantId = tenant, SiteId = site, CurrentSlotId = slot, VehicleType = category,
        EntryTime = at.AddMinutes(-10), LocationScannedAt = slot.HasValue ? at.AddMinutes(-5) : null,
        CreatedAt = at.AddMinutes(-10), SessionStatus = "ACTIVE", Version = 1
    };

    private ReservationRow Booking(int slot, DateTimeOffset start, DateTimeOffset end) => new()
    {
        Id = Guid.NewGuid(), AccountId = Guid.NewGuid(), TenantId = tenant, SiteId = site, TargetSlotId = Slot(slot),
        ExpectedStartTime = start, ExpectedEndTime = end, CreatedAt = at.AddHours(-1),
        VehicleType = "CAR", Status = "CONFIRMED", AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":0}}"""
    };

    [QuoteDatabaseFact]
    public async Task PG01_PG03_RecordedVisitDepartureAndIndependentVisibleStock()
    {
        var visit = Visit(Slot(6), "MOTORCYCLE");
        writer.Add(visit);
        await writer.SaveChangesAsync();
        var body = Body(5, true);
        var full = await Data(body);
        Assert.Equal(5, full["resources"]!.AsArray().Count(r => r!["calculation"] is not null));
        foreach (var data in new[] { full, await NarrowMotorcycle() })
        {
            Measure(data, "g", "exact", 5);
            Measure(data, "w", "exact", 5);
            Measure(data, "b", "inapplicable");
            var motorcycle = Row(data, 6);
            Assert.True((bool?)motorcycle["actuallyOccupied"]);
            Assert.True((bool?)motorcycle["occupiedAtTarget"]);
            Assert.Null(motorcycle["calculation"]);
        }
        visit.RecordDeparture(await DbTime(), null);
        await writer.SaveChangesAsync();
        var departed = Row(await Data(body), 6);
        Assert.False((bool?)departed["actuallyOccupied"]);
        Assert.False((bool?)departed["occupiedAtTarget"]);

        writer.AddRange(Visit(Slot(1), "MOTORCYCLE"), Visit(Slot(2)), Visit(Slot(3)));
        await writer.SaveChangesAsync();
        body = Body();
        Rows(body, "registered")[1]!["eligibleAtPoint"] = false;
        Rows(body, "visible")[1]!["eligible"] = false;
        Rows(body, "registered")[2]!["fixedBackup"] = true;
        Rows(body, "visible")[2]!["fixedBackup"] = true;
        var constrained = await Data(body);
        Measure(constrained, "g", "exact", 2);
        foreach (var i in new[] { 1, 2, 3 })
        {
            Assert.True((bool?)Row(constrained, i)["actuallyOccupied"]);
            Assert.False((bool?)Row(constrained, i)["calculation"]!["generallyAvailable"]);
        }
        Assert.All(observers.Where(o => o.Selects > 0), o => Assert.Equal(6, o.Selects));
        Assert.Equal(4, observers.Count(o => o.Selects == 6));

        async Task<JsonNode> NarrowMotorcycle()
        {
            Only(body, 6);
            var data = await Data(body);
            Assert.Single(data["resources"]!.AsArray());
            for (var i = 1; i <= 5; i++) Assert.DoesNotContain(Slot(i).ToString(), data.ToJsonString());
            return data;
        }
    }

    [QuoteDatabaseFact]
    public async Task PG02_OneFactReadAcrossVisiblePopulations()
    {
        writer.Add(Visit(Slot(1)));
        await writer.SaveChangesAsync();
        var stock = Enumerable.Range(1, 5).Select(i => new NamedCapacityResource(Slot(i), ["CAR"], true, null)).ToArray();
        var baseline = new DiscoveryCapacityScope(tenant, site, ResourceAvailabilityTestHost.Version, at, stock, true, false);
        foreach (var count in new[] { -1, 0, 1, 64, 2048 })
        {
            using var request = app.Services.CreateScope();
            var reader = request.ServiceProvider.GetRequiredService<IDiscoveryCapacityBatchReader>();
            var visible = Enumerable.Range(1, Math.Max(count, 0)).Select(i =>
                new DiscoveryVisibleResource(Slot(i), i <= 5 ? "CAR" : "MOTORCYCLE", i <= 5, false)).ToArray();
            var scope = baseline with { VisibleInventory = count < 0 ? null :
                new(tenant, site, baseline.ConfigurationVersion, at, "CAR", null, null, true, visible) };
            var calc = Assert.Single(await reader.ReadAsync([scope], "CAR", null, null, default)).Calculation!;
            var commands = observers.Last().Selects;
            output.WriteLine($"PG02 visible={count} union={Math.Max(5, count)} selects={commands}");
            Assert.Equal(6, commands);
            Assert.Equal(5, calc.Resources.Count);
            Assert.Equal(visible.Length, calc.OccupationObservations.Count);
            Assert.Equal(AvailabilityMeasure.Known(4), calc.G);
            Assert.Equal(AvailabilityMeasure.Known(4), calc.W);
        }
    }

    [QuoteDatabaseFact]
    public async Task PG04_DatabaseClockForecastAndBufferedHalfOpenStay()
    {
        await writer.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO operational_policies (tenant_id, site_id, arrival_late_tolerance_enabled)
            VALUES ({tenant}, {site}, false)
            """);
        var start = at.AddHours(1);
        var end = start.AddHours(1);
        writer.AddRange(Visit(Slot(6), "MOTORCYCLE"), Booking(1, start.AddMinutes(20), end),
            Booking(2, end, end.AddHours(1)), Booking(3, end.AddMinutes(15), end.AddHours(1)));
        await writer.SaveChangesAsync();

        async Task Check(JsonObject body, int? bookable, bool projected)
        {
            foreach (var narrowed in new[] { false, true })
            {
                if (narrowed) Only(body, 6);
                var data = await Data(body);
                Assert.Equal(narrowed ? 1 : 6, data["resources"]!.AsArray().Count);
                Measure(data, "g", "exact", 5);
                Measure(data, "w", bookable.HasValue ? "inapplicable" : "exact", bookable.HasValue ? null : 5);
                Measure(data, "b", bookable.HasValue ? "exact" : "inapplicable", bookable);
                Assert.True((bool?)Row(data, 6)["actuallyOccupied"]);
                Assert.Equal(projected, (bool?)Row(data, 6)["occupiedAtTarget"]);
            }
        }

        JsonObject Future(DateTimeOffset point)
        {
            var b = Body(5, true);
            b["binding"]!["evaluation"] = new JsonObject { ["mode"] = "futurePoint", ["targetAt"] = point.UtcDateTime };
            return b;
        }
        JsonObject Stay()
        {
            var b = Body(5, true);
            b["binding"]!["evaluation"] = new JsonObject { ["mode"] = "interval", ["startAt"] = start.UtcDateTime,
                ["endAt"] = end.UtcDateTime };
            b["registered"]!["stayComplete"] = true;
            foreach (var member in Rows(b, "registered")) member!["eligibleThroughoutStay"] = true;
            return b;
        }

        await Check(Body(5, true), null, true);
        await Check(Future(at.AddHours(4).AddMinutes(-1)), null, true);
        await Check(Future(at.AddHours(4).AddMinutes(1)), null, false);
        await Check(Stay(), 4, true);
        var platform = await writer.Set<OperationalPolicyRow>().SingleAsync(p => p.SiteId == null);
        var previous = platform.InterBookingBufferMinutes;
        Assert.Equal(0, previous);
        try
        {
            platform.InterBookingBufferMinutes = 15;
            await writer.SaveChangesAsync();
            await Check(Stay(), 3, true);
        }
        finally
        {
            platform.InterBookingBufferMinutes = previous;
            await writer.SaveChangesAsync();
        }
    }

    [QuoteDatabaseFact]
    public async Task PG04_ExclusiveForecastBoundaryOnOneDatabaseInstant()
    {
        // A client cannot know the evaluation timestamp of its upcoming HTTP request.
        // Pin the exact equality case at the fact-to-calculation boundary of a real DB snapshot.
        writer.Add(Visit(Slot(1)));
        await writer.SaveChangesAsync();
        await writer.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO operational_policies (tenant_id, site_id, arrival_late_tolerance_enabled)
            VALUES ({tenant}, {site}, false)
            """);
        await using var tx = await writer.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
        await writer.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY");
        var instant = await DbTime();
        var policies = writer.Set<OperationalPolicyRow>().AsNoTracking();
        var duration = DiscoveryCapacityPolicies.Duration(await policies.SingleAsync(p => p.SiteId == null),
            await policies.SingleAsync(p => p.SiteId == site), DiscoveryCapacityPolicies.Projection);
        Assert.Equal(TimeSpan.FromHours(4), duration);
        var stock = new NamedCapacityResource(Slot(1), ["CAR"], true, null);
        var scope = new DiscoveryCapacityScope(tenant, site, ResourceAvailabilityTestHost.Version, instant, [stock], true, false);
        foreach (var offset in new[] { -10L, 0L, 10L }) // one PostgreSQL microsecond on each side
        {
            var point = instant.Add(duration!.Value).AddTicks(offset);
            var query = new DiscoveryFactBatchQuery(writer, [scope], point, [point]);
            var visits = await query.Sessions().ToArrayAsync();
            Assert.Single(visits);
            var bookings = await query.Bookings(instant, offset < 0 ? [site] : []).ToArrayAsync();
            var pins = await query.Allocations().ToArrayAsync();
            Assert.Empty(bookings);
            Assert.Empty(pins);
            var target = new AvailabilityTarget(AvailabilityEvaluationPurpose.FuturePoint, "CAR", instant, point, duration);
            var facts = new SmartParking.OperationService.Application.Reservations.ReservationAvailabilityFacts(bookings, visits, pins, null);
            var calc = facts.Calculate(target, [stock], AvailabilityCoverage.Complete, default, [Slot(1)]);
            var observed = Assert.Single(calc.OccupationObservations);
            Assert.True(observed.ActuallyOccupied);
            Assert.Equal(offset < 0, observed.OccupiedAtTarget);
            Assert.Equal(AvailabilityMeasure.Known(offset < 0 ? 0 : 1), calc.G);
            Assert.Equal(AvailabilityMeasure.Known(offset < 0 ? 0 : 1), calc.W);
        }
        await tx.CommitAsync();
    }

    [QuoteDatabaseFact]
    public async Task PG_E2d_FutureAdmissionOwnersAndScope()
    {
        await writer.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO operational_policies (tenant_id, site_id, arrival_late_tolerance_enabled)
            VALUES ({tenant}, {site}, false)
            """);
        var point = at.AddHours(1);
        var owner = Booking(1, at.AddDays(2), at.AddDays(2).AddHours(1));
        var foreign = Booking(1, owner.ExpectedStartTime, owner.ExpectedEndTime);
        foreign.TenantId = Guid.NewGuid();
        var entrant = Visit(null);
        writer.AddRange(owner, foreign);
        await writer.SaveChangesAsync();
        entrant.ReservationId = owner.Id;
        writer.Add(entrant);
        await writer.SaveChangesAsync();

        async Task<JsonNode> Check(int general, int? headroom, int selects = 7)
        {
            var body = Body(5, true);
            body["binding"]!["evaluation"] = new JsonObject { ["mode"] = "futurePoint", ["targetAt"] = point.UtcDateTime };
            var full = await Data(body);
            Assert.Equal(selects, observers.Last().Selects);
            Only(body, 6);
            var narrow = await Data(body);
            Assert.Equal(selects, observers.Last().Selects);
            Assert.Single(narrow["resources"]!.AsArray());
            Assert.Null(Row(narrow, 6)["calculation"]);
            foreach (var data in new[] { full, narrow })
            {
                Measure(data, "g", "exact", general);
                Measure(data, "w", headroom.HasValue ? "exact" : "unknown", headroom);
            }
            return full;
        }
        var scope = new DiscoveryCapacityScope(tenant, site, ResourceAvailabilityTestHost.Version, at, [], true, false);
        var query = new DiscoveryFactBatchQuery(writer, [scope], point, [point]);
        async Task AdmissionOnly()
        {
            Assert.Empty(await query.Bookings(at, []).ToArrayAsync());
            Assert.Equal(owner.Id, Assert.Single(await query.Bookings(at, [site]).ToArrayAsync()).Id);
            await Check(5, 4);
        }
        await AdmissionOnly();
        owner.Status = "CANCELLED";
        await writer.SaveChangesAsync();
        await AdmissionOnly();
        entrant.ReservationId = foreign.Id;
        await writer.SaveChangesAsync();
        Assert.Empty(await query.Bookings(at, [site]).ToArrayAsync());
        await Check(5, null);

        entrant.ReservationId = owner.Id;
        owner.Status = "CONFIRMED";
        owner.ExpectedStartTime = point.AddMinutes(-5);
        owner.ExpectedEndTime = point.AddHours(1);
        await writer.SaveChangesAsync();
        await Check(4, 4);

        var revisions = await writer.Set<OperationalPolicyRow>().Where(p => p.SiteId == null || p.SiteId == site)
            .Select(p => new { p.SiteId, p.Id, p.Version }).ToArrayAsync();
        owner.CreatedAt = await DbTime();
        owner.ExpectedStartTime = point.AddMinutes(10);
        owner.AcceptedOperationalPolicySnapshot = System.Text.Json.JsonSerializer.Serialize(new {
            Platform = revisions.Single(p => p.SiteId == null), Site = revisions.Single(p => p.SiteId == site) });
        await writer.SaveChangesAsync();
        await Check(4, 4, selects: 8);

        point = at.AddHours(5);
        owner.Status = "PARKING";
        owner.ExpectedStartTime = at.AddHours(-2);
        owner.ExpectedEndTime = at.AddMinutes(-30);
        owner.AcceptedOperationalPolicySnapshot = """{"Values":{"RESERVATION_PROTECTION_WINDOW":0}}""";
        entrant.CurrentSlotId = Slot(2);
        entrant.LocationScannedAt = at.AddMinutes(-5);
        writer.Add(new SlotAllocationRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
            ReservationId = owner.Id, ParkingSessionId = entrant.Id, SlotId = Slot(2), AllocationStatus = "OCCUPIED",
            AllocatedStartTime = at.AddMinutes(-10), AllocatedEndTime = at.AddHours(6), CreatedAt = at.AddMinutes(-10) });
        await writer.SaveChangesAsync();
        var tail = await Check(4, 4);
        Assert.True((bool?)Row(tail, 1)["calculation"]!["generallyAvailable"]);
        Assert.True((bool?)Row(tail, 2)["actuallyOccupied"]);
        Assert.False((bool?)Row(tail, 2)["occupiedAtTarget"]);
    }

    [QuoteDatabaseFact]
    public async Task PG_E2d_FutureOwnerUnionSentinel()
    {
        var expired = Guid.NewGuid();
        var healthy = Guid.NewGuid();
        var point = at.AddHours(2);
        var scopes = new[] { site, expired, healthy }.Select((id, i) => new DiscoveryCapacityScope(
            tenant, id, ResourceAvailabilityTestHost.Version, at, [new(Slot(i + 1), ["CAR"], true, true)], true, false)).ToArray();
        var accepted = """{"Values":{"RESERVATION_PROTECTION_WINDOW":240}}""";
        var owners = new Dictionary<Guid, Guid>();
        foreach (var scope in scopes)
        {
            await writer.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO operational_policies (tenant_id, site_id, arrival_late_tolerance_enabled)
                VALUES ({tenant}, {scope.SiteId}, false)
                """);
            if (scope.SiteId == healthy) continue;
            var start = point.AddHours(1);
            Assert.Equal(2048, await writer.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO reservations(tenant_id,site_id,account_id,target_slot_id,expected_start_time,expected_end_time,
                    status,accepted_operational_policy_snapshot)
                SELECT {tenant},{scope.SiteId},gen_random_uuid(),{scope.Resources.Single().SlotId},
                    {start} + n * interval '1 second',{start} + (n+1) * interval '1 second','CONFIRMED',CAST({accepted} AS jsonb)
                FROM generate_series(0,2047) n
                """));
            var owner = Booking(4, at.AddDays(2), at.AddDays(2).AddHours(1));
            owner.SiteId = scope.SiteId;
            owners.Add(scope.SiteId, owner.Id);
            writer.Add(owner);
            await writer.SaveChangesAsync();
            var entrant = Visit(null);
            entrant.SiteId = scope.SiteId;
            entrant.ReservationId = owner.Id;
            writer.Add(entrant);
            await writer.SaveChangesAsync();
        }

        using var request = app.Services.CreateScope();
        var db = request.ServiceProvider.GetRequiredService<ReservationDbContext>();
        await db.Database.OpenConnectionAsync();
        // Exercise different resolved horizons within one snapshot without changing the shared platform revision.
        await db.Database.ExecuteSqlRawAsync("CREATE TEMP TABLE operational_policies AS SELECT * FROM public.operational_policies");
        var bounds = """{"OCCUPANCY_VALIDITY_TIMESPAN":{"minimum":60,"maximum":240}}""";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE pg_temp.operational_policies SET override_bounds = override_bounds || CAST({bounds} AS jsonb) WHERE site_id IS NULL
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE pg_temp.operational_policies SET occupancy_validity_timespan_hours = 1 WHERE site_id = {expired}
            """);
        var reader = request.ServiceProvider.GetRequiredService<IDiscoveryCapacityBatchReader>();
        var result = await reader.ReadAsync(scopes, "CAR", point, null, default);
        Assert.Equal(7, observers.Last().Selects);
        var overflow = result[0].Calculation!;
        Assert.Equal(TimeSpan.FromHours(4), overflow.Target.OccupancyValidity);
        Assert.Equal((AvailabilityMeasure.Unknown, AvailabilityMeasure.Unknown), (overflow.G, overflow.W));
        var complete = result[1].Calculation!;
        Assert.Equal(TimeSpan.FromHours(1), complete.Target.OccupancyValidity);
        Assert.Equal((AvailabilityMeasure.Known(0), AvailabilityMeasure.Known(0)), (complete.G, complete.W));
        Assert.Equal((1, 1), (result[2].Calculation!.G.Exact, result[2].Calculation!.W.Exact));
        var query = new DiscoveryFactBatchQuery(db, scopes, point, [point, point, point]);
        var rows = await query.Bookings(at, [site, healthy]).ToArrayAsync();
        Assert.Equal(2049, rows.Count(r => r.SiteId == site));
        Assert.Equal(2048, rows.Count(r => r.SiteId == expired));
        Assert.Contains(rows, r => r.Id == owners[site]);
        Assert.DoesNotContain(rows, r => r.Id == owners[expired]);
    }

    [QuoteDatabaseFact]
    public async Task PG05_ForeignFactsAndConflictingSiteOwner()
    {
        foreach (var pair in new[] { (Guid.NewGuid(), site), (tenant, Guid.NewGuid()) })
        {
            var claim = Booking(1, at.AddMinutes(-1), at.AddHours(1));
            var located = Visit(Slot(1));
            var admission = Visit(null);
            claim.TenantId = located.TenantId = admission.TenantId = pair.Item1;
            claim.SiteId = located.SiteId = admission.SiteId = pair.Item2;
            writer.AddRange(claim, located, admission);
            await writer.SaveChangesAsync();
            // The physical exclusion constraint is global by slot; use a distinct pin for each owner.
            writer.Add(new SlotAllocationRow { Id = Guid.NewGuid(), TenantId = pair.Item1, SiteId = pair.Item2,
                ReservationId = claim.Id, SlotId = Slot(pair.Item2 == site ? 2 : 3), AllocationStatus = "RESERVED",
                AllocatedStartTime = at.AddMinutes(-1), AllocatedEndTime = at.AddHours(1), CreatedAt = at });
            await writer.SaveChangesAsync();
        }
        var body = Body();
        foreach (var slot in new[] { 1, 2, 3 })
        {
            var selected = (JsonObject)body.DeepClone();
            Only(selected, slot);
            var data = await Data(selected);
            Measure(data, "g", "exact", 5);
            Measure(data, "w", "exact", 5);
            var row = Assert.Single(data["resources"]!.AsArray())!;
            Assert.Equal(Slot(slot), row["slotId"]!.GetValue<Guid>());
            Assert.False((bool?)row["actuallyOccupied"]);
            Assert.False((bool?)row["calculation"]!["commercialCommitment"]);
            Assert.False((bool?)row["calculation"]!["effectiveAllocation"]);
        }
        writer.Add(new StructureSiteStateRow { SiteId = site, TenantId = Guid.NewGuid(), Active = true });
        await writer.SaveChangesAsync();
        var conflict = await Data(body);
        Measure(conflict, "g", "unknown");
        Assert.Empty(conflict["resources"]!.AsArray());
        Assert.Equal("CALCULATION_UNKNOWN", (string?)conflict["reason"]);
        var before = observers.Sum(o => o.Selects);
        foreach (var field in new[] { "tenantId", "siteId" })
        {
            var mismatch = (JsonObject)body.DeepClone();
            mismatch["binding"]![field] = Guid.NewGuid();
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(mismatch)).Status);
        }
        Assert.Equal(before, observers.Sum(o => o.Selects));
    }

    [QuoteDatabaseFact]
    public async Task PG06_AtomicDepartureAndBookingAcrossSnapshot()
    {
        var visit = Visit(Slot(1));
        writer.Add(visit);
        await writer.SaveChangesAsync();
        var committed = false;
        onSessions = async (command, ct) =>
        {
            if (committed) return;
            await using var probe = command.Connection!.CreateCommand();
            probe.Transaction = command.Transaction;
            probe.CommandText = "SELECT current_setting('transaction_isolation') || '/' || current_setting('transaction_read_only')";
            Assert.Equal("repeatable read/on", await probe.ExecuteScalarAsync(ct));
            visit.RecordDeparture(await DbTime(), null);
            writer.Add(Booking(2, at.AddMinutes(-1), at.AddHours(1)));
            await writer.SaveChangesAsync(ct);
            committed = true;
        };
        var before = await Data(Body());
        Assert.True(committed);
        Assert.True((bool?)Row(before, 1)["actuallyOccupied"]);
        Assert.False((bool?)Row(before, 2)["calculation"]!["commercialCommitment"]);
        var after = await Data(Body());
        Assert.False((bool?)Row(after, 1)["actuallyOccupied"]);
        Assert.True((bool?)Row(after, 2)["calculation"]!["commercialCommitment"]);
        Measure(before, "g", "exact", 4);
        Measure(after, "g", "exact", 4);
    }

    [QuoteDatabaseFact]
    public Task PG07_BoundedVisits() => CheckOverflow("visits");

    [QuoteDatabaseFact]
    public Task PG07_BoundedBookings() => CheckOverflow("bookings");

    [QuoteDatabaseFact]
    public Task PG07_BoundedAllocations() => CheckOverflow("allocations");

    private async Task CheckOverflow(string family)
    {
        var commercial = Booking(1, at.AddMinutes(-1), at.AddHours(1));
        writer.AddRange(commercial, Visit(Slot(2)));
        await writer.SaveChangesAsync();
        // All bulk rows are applicable but outside registered stock. Each family independently crosses its limit.
        async Task Insert(int n)
        {
            FormattableString sql = family switch
            {
                "visits" => $"""
                    INSERT INTO parking_sessions(tenant_id,site_id,vehicle_type,current_slot_id)
                    SELECT {tenant},{site},'MOTORCYCLE',gen_random_uuid() FROM generate_series(1,{n})
                    """,
                "bookings" => $"""
                    INSERT INTO reservations(tenant_id,site_id,account_id,target_slot_id,expected_start_time,expected_end_time,status)
                    SELECT {tenant},{site},gen_random_uuid(),gen_random_uuid(),{at.AddMinutes(-1)},{at.AddHours(1)},'CONFIRMED'
                    FROM generate_series(1,{n})
                    """,
                _ => $"""
                    INSERT INTO slot_allocations(tenant_id,site_id,slot_id,allocated_start_time,allocated_end_time)
                    SELECT {tenant},{site},gen_random_uuid(),{at.AddMinutes(-1)},{at.AddHours(1)} FROM generate_series(1,{n})
                    """
            };
            Assert.Equal(n, await writer.Database.ExecuteSqlInterpolatedAsync(sql));
        }
        await Insert(ReservationAvailability.AdvisoryFactLimit - (family == "allocations" ? 0 : 1));
        var complete = await Data(Body());
        Measure(complete, "g", "exact", 3);
        await Insert(7);
        var now = await DbTime();
        var scope = new DiscoveryCapacityScope(tenant, site, ResourceAvailabilityTestHost.Version, now, [], true, false);
        var query = new DiscoveryFactBatchQuery(writer, [scope], now, [now]);
        var materialized = family switch
        {
            "visits" => (await query.Sessions().ToArrayAsync()).Length,
            "bookings" => (await query.Bookings(now, [site]).ToArrayAsync()).Length,
            _ => (await query.Allocations().ToArrayAsync()).Length
        };
        Assert.Equal(2049, materialized);
        var overflow = await Data(Body());
        Measure(overflow, "g", "unknown");
        Measure(overflow, "w", "unknown");
        if (family == "visits") Assert.Null(Row(overflow, 2)["actuallyOccupied"]);
        else Assert.True((bool?)Row(overflow, 2)["actuallyOccupied"]);
        var commitment = Row(overflow, 1)["calculation"]!["commercialCommitment"];
        // AV-11: incomplete allocations cannot establish the effective bay of a named reservation.
        if (family == "visits") Assert.True((bool?)commitment);
        else Assert.Null(commitment);
    }

    [QuoteDatabaseFact]
    public async Task PG07_OneUncertainNamedClaimRetainsCertifiedMinimum()
    {
        var uncertain = Booking(1, at.AddHours(1), at.AddHours(2));
        uncertain.AcceptedOperationalPolicySnapshot = null;
        writer.Add(uncertain);
        await writer.SaveChangesAsync();
        var data = await Data(Body());
        Measure(data, "g", "lowerBound", 4);
        Assert.Null(Row(data, 1)["calculation"]!["advanceProtection"]);
    }

    [QuoteDatabaseFact]
    public async Task PG08_BlockedDeadlineDisconnectAndSixteenRecoveredPermits()
    {
        await Data(Body());
        await using var locker = new NpgsqlConnection(connection);
        await locker.OpenAsync();

        async Task Lock(NpgsqlTransaction tx)
        {
            await using var cmd = new NpgsqlCommand("LOCK TABLE parking_sessions IN ACCESS EXCLUSIVE MODE", locker, tx);
            await cmd.ExecuteNonQueryAsync();
        }

        async Task WaitForBlocked(int expected)
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            while (true)
            {
                var count = await writer.Database.SqlQuery<int>($"""
                    SELECT count(*)::int AS "Value" FROM pg_stat_activity WHERE datname = current_database()
                    AND {locker.ProcessID} = ANY(pg_blocking_pids(pid)) AND wait_event_type = 'Lock'
                    AND query LIKE '%FROM parking_sessions f%'
                    """).SingleAsync(limit.Token);
                if (count == expected) return;
                await Task.Delay(5, limit.Token);
            }
        }

        await using (var tx = await locker.BeginTransactionAsync())
        {
            await Lock(tx);
            var deadline = Send(Body());
            await WaitForBlocked(1);
            var timedOut = await deadline;
            Assert.Equal(HttpStatusCode.GatewayTimeout, timedOut.Status);
            Assert.Contains("DEPENDENCY_TIMEOUT", Encoding.UTF8.GetString(timedOut.Bytes));
            await WaitForBlocked(0);
            using var disconnect = new CancellationTokenSource();
            var aborted = Send(Body(), disconnect.Token);
            await WaitForBlocked(1);
            disconnect.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => aborted);
            await WaitForBlocked(0);
            await tx.RollbackAsync();
        }
        // Reach capacity again after both cancellations. All sixteen must be inside real blocked SQL.
        await using (var tx = await locker.BeginTransactionAsync())
        {
            await Lock(tx);
            var wave = Enumerable.Range(0, 16).Select(_ => Send(Body())).ToArray();
            try
            {
                await WaitForBlocked(16);
                Assert.Equal(HttpStatusCode.TooManyRequests, (await Send(Body())).Status);
            }
            finally
            {
                await tx.RollbackAsync();
                var responses = await Task.WhenAll(wave);
                Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.Status));
            }
        }
        Measure(await Data(Body()), "w", "exact", 5);
        await NoOpenTransaction();
    }

    private async Task NoOpenTransaction()
    {
        var open = await writer.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM pg_stat_activity WHERE pid <> pg_backend_pid()
            AND datname=current_database() AND application_name={new NpgsqlConnectionStringBuilder(connection).ApplicationName}
            AND xact_start IS NOT NULL
            """).SingleAsync();
        Assert.Equal(0, open);
    }

    [QuoteDatabaseFact]
    public async Task PG09_PG10_WireSizeLatencyAndParallelReads()
    {
        writer.AddRange(Visit(Slot(1)), Booking(2, at.AddMinutes(-1), at.AddHours(1)), Visit(null));
        await writer.SaveChangesAsync();
        foreach (var cars in new[] { 5, 256, 2048 })
            await MeasureProfile(cars, cars - 2, cars - 3);
        await NoOpenTransaction();
    }

    [QuoteDatabaseFact]
    public async Task PG10_RepresentativeOccupiedAndAllocatedSite()
    {
        writer.AddRange(Enumerable.Range(1, 32).Select(i => Visit(Slot(i))));
        writer.AddRange(Enumerable.Range(1, 8).Select(_ => Visit(null)));
        var bookings = Enumerable.Range(33, 24).Select(i => Booking(i, at.AddMinutes(-1), at.AddHours(1))).ToArray();
        writer.AddRange(bookings);
        await writer.SaveChangesAsync();
        foreach (var booking in bookings.Take(8))
        {
            writer.Add(new SlotAllocationRow { Id = Guid.NewGuid(), TenantId = tenant, SiteId = site,
                ReservationId = booking.Id, SlotId = booking.TargetSlotId!.Value, AllocationStatus = "RESERVED",
                AllocatedStartTime = at.AddMinutes(-1), AllocatedEndTime = at.AddHours(1), CreatedAt = at });
        }
        await writer.SaveChangesAsync();
        await MeasureProfile(256, 200, 192);
        await NoOpenTransaction();
    }

    private async Task MeasureProfile(int cars, int generallyAvailable, int walkIn)
    {
        var template = Body(cars);
        var warm = await Send((JsonObject)template.DeepClone());
        output.WriteLine($"warm: stock={cars} status={(int)warm.Status} ms={warm.Ms:F2}");
        Assert.Equal(HttpStatusCode.OK, warm.Status);
        foreach (var parallel in new[] { 1, 4 })
        {
            var prior = observers.Count;
            var allocation = GC.GetTotalAllocatedBytes(true);
            var samples = new List<(HttpStatusCode Status, byte[] Bytes, int Input, double Ms)>();
            for (var wave = 0; wave < 12 / parallel; wave++)
            {
                var tasks = Enumerable.Range(0, parallel).Select(_ => Send((JsonObject)template.DeepClone()));
                samples.AddRange(await Task.WhenAll(tasks));
            }
            var allocated = GC.GetTotalAllocatedBytes(true) - allocation;
            var ordered = samples.Select(s => s.Ms).Order().ToArray();
            var reads = observers.Skip(prior).Select(o => o.Selects).ToArray();
            output.WriteLine($"PG10 stock={cars} parallel={parallel} n={samples.Count} median={(ordered[5]+ordered[6])/2:F2} " +
                $"p95={ordered[11]:F2} max={ordered[^1]:F2} input={samples.Min(s=>s.Input)}..{samples.Max(s=>s.Input)} " +
                $"bytes={samples.Min(s=>s.Bytes.Length)}..{samples.Max(s=>s.Bytes.Length)} selects={string.Join(',', reads)} " +
                $"timeout={samples.Count(s=>s.Status==HttpStatusCode.GatewayTimeout)} overload={samples.Count(s=>s.Status==HttpStatusCode.TooManyRequests)} " +
                $"processAllocated={allocated}");
            Assert.Equal(samples.Count, reads.Length);
            Assert.All(reads, n => Assert.Equal(6, n));
            foreach (var sample in samples)
            {
                Assert.Equal(HttpStatusCode.OK, sample.Status);
                Assert.InRange(sample.Bytes.Length, 1, 786432);
                var data = JsonNode.Parse(sample.Bytes)!["data"]!;
                Measure(data, "g", "exact", generallyAvailable);
                Measure(data, "w", "exact", walkIn);
                var rows = data["resources"]!.AsArray();
                Assert.Equal(cars, rows.Count);
                Assert.All(rows, r => { Assert.NotNull(r!["actuallyOccupied"]); Assert.NotNull(r["calculation"]); });
            }
        }
    }
}
