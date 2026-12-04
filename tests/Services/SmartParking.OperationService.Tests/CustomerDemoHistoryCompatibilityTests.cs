using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Usecase.ParkingSessions.Queries.InternalParkingHistory;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;

namespace SmartParking.OperationService.Tests;

public sealed class CustomerDemoHistoryCompatibilityTests
{
    [CustomerDemoHistoryFact]
    public async Task CompiledFixtureReturnsEverySessionOnlyToTheExpectedDriver()
    {
        using var fixture = ReadFixture();
        var root = fixture.RootElement;
        await using var db = await CreateDb(root);
        var reader = new ParkingSessionRepository(db);
        var expected = root.GetProperty("expected").EnumerateArray().ToArray();
        var seen = new HashSet<Guid>();
        Assert.Equal(600 + (root.GetProperty("includeLive").GetBoolean() ? 12 : 0), expected.Length);
        Assert.Equal(7, root.GetProperty("drivers").GetArrayLength());

        foreach (var driver in root.GetProperty("drivers").EnumerateArray())
        {
            var account = driver.GetGuid();
            var rows = await reader.ListInternalHistoryAsync(account, "ALL", Periods(root, account), default);
            var own = expected.Where(e => e.GetProperty("driverAccountId").GetGuid() == account).ToArray();
            Assert.Equal(own.Select(e => e.GetProperty("sessionId").GetGuid()).Order(),
                rows.Select(r => r.ParkingSessionId).Order());
            foreach (var row in rows)
            {
                Assert.True(seen.Add(row.ParkingSessionId), "A session was returned to multiple Drivers.");
                var binding = Assert.Single(own, e => e.GetProperty("sessionId").GetGuid() == row.ParkingSessionId);
                Assert.Equal(binding.GetProperty("classification").GetString(), row.Classification);
            }
            var active = await reader.ListInternalHistoryAsync(account, "ACTIVE", Periods(root, account), default);
            Assert.Equal(own.Count(e => e.GetProperty("exitTime").ValueKind == JsonValueKind.Null), active.Count);
        }
        Assert.Equal(expected.Length, seen.Count);
        Assert.Empty(await reader.ListInternalHistoryAsync(Guid.NewGuid(), "ALL", [], default));
    }

    [CustomerDemoHistoryFact]
    public async Task CompiledWalkInsRequireTheActualRegistrationPeriodAndPlate()
    {
        using var fixture = ReadFixture();
        var root = fixture.RootElement;
        await using var db = await CreateDb(root);
        var reader = new ParkingSessionRepository(db);
        var expected = root.GetProperty("expected").EnumerateArray().ToArray();
        foreach (var driver in root.GetProperty("drivers").EnumerateArray())
        {
            var account = driver.GetGuid();
            var booked = expected.Where(e => e.GetProperty("driverAccountId").GetGuid() == account &&
                e.GetProperty("classification").GetString() == "RESERVATION")
                .Select(e => e.GetProperty("sessionId").GetGuid()).Order().ToArray();
            var periods = Periods(root, account);
            var future = periods.Select(p => p with
                { RegisteredAt = root.GetProperty("referenceTime").GetDateTimeOffset().AddDays(1) }).ToArray();
            var wrongPlates = periods.Select(p => p with { CanonicalPlate = "59Z99999" }).ToArray();
            foreach (var rejectedPeriods in new[] { future, wrongPlates })
            {
                var rows = await reader.ListInternalHistoryAsync(account, "ALL", rejectedPeriods, default);
                Assert.Equal(booked, rows.Select(r => r.ParkingSessionId).Order());
            }
        }
    }

    private static JsonDocument ReadFixture() => JsonDocument.Parse(File.ReadAllText(
        Environment.GetEnvironmentVariable("SMARTPARK_CUSTOMER_DEMO_HISTORY_FIXTURE")!));

    private static InternalRegistrationPeriod[] Periods(JsonElement root, Guid account) =>
        root.GetProperty("vehicles").EnumerateArray().Where(v => v.GetProperty("account_id").GetGuid() == account)
            .Select(v => new InternalRegistrationPeriod(v.GetProperty("id").GetGuid(),
                v.GetProperty("normalized_plate").GetString()!, v.GetProperty("vehicle_type").GetString()!,
                v.GetProperty("created_at").GetDateTimeOffset(),
                v.GetProperty("deleted_at").ValueKind == JsonValueKind.Null ? null :
                    v.GetProperty("deleted_at").GetDateTimeOffset())).ToArray();

    private static async Task<ReservationDbContext> CreateDb(JsonElement root)
    {
        var db = new ReservationDbContext(new DbContextOptionsBuilder<ReservationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var r in root.GetProperty("reservations").EnumerateArray())
            db.Reservations.Add(new ReservationRow
            {
                Id = r.GetProperty("id").GetGuid(), AccountId = r.GetProperty("account_id").GetGuid(),
                TenantId = r.GetProperty("tenant_id").GetGuid(), SiteId = r.GetProperty("site_id").GetGuid(),
                Status = r.GetProperty("status").GetString()!
            });
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        db.ParkingSessions.AddRange(root.GetProperty("sessions").Deserialize<ParkingSessionRow[]>(options)!);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return db;
    }
}
