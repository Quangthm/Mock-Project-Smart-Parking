using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Usecase.ParkingSessions.Queries.InternalParkingHistory;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;

namespace SmartParking.OperationService.Tests;

public sealed class InternalParkingHistoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Account = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Foreign = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid Tenant = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid Site = Guid.Parse("30000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task ReservationPath_IncludesOwnAndExcludesForeign()
    {
        var ownReservationId = Guid.Parse("40000000-0000-0000-0000-000000000001");
        var foreignReservationId = Guid.Parse("40000000-0000-0000-0000-000000000002");
        await using var db = await CreateDb(
            new ReservationRow { Id = ownReservationId, TenantId = Tenant, SiteId = Site, AccountId = Account, Status = "COMPLETED" },
            new ReservationRow { Id = foreignReservationId, TenantId = Tenant, SiteId = Site, AccountId = Foreign, Status = "COMPLETED" },
            CreateSession(Guid.Parse("50000000-0000-0000-0000-000000000001"), ownReservationId, Account, Now),
            CreateSession(Guid.Parse("50000000-0000-0000-0000-000000000002"), foreignReservationId, Foreign, Now));

        var rows = await new ParkingSessionRepository(db).ListInternalHistoryAsync(
            Account, "ALL", [], CancellationToken.None);

        Assert.Single(rows);
        Assert.Equal(ownReservationId, rows[0].ReservationId);
    }

    [Fact]
    public async Task ContradictoryReservationAccount_IsExcluded()
    {
        var reservationId = Guid.Parse("40000000-0000-0000-0000-000000000003");
        await using var db = await CreateDb(
            new ReservationRow { Id = reservationId, TenantId = Tenant, SiteId = Site, AccountId = Account, Status = "COMPLETED" },
            CreateSession(Guid.Parse("50000000-0000-0000-0000-000000000003"), reservationId, Foreign, Now));

        var rows = await new ParkingSessionRepository(db).ListInternalHistoryAsync(
            Account, "ALL", [], CancellationToken.None);

        Assert.Empty(rows);
    }

    [Fact]
    public async Task WalkIn_StrictRegistrationBoundaries()
    {
        var period = new InternalRegistrationPeriod(
            Guid.Parse("60000000-0000-0000-0000-000000000001"),
            "51A12345", "CAR", Now, Now.AddDays(1));
        for (var index = 0; index < 4; index++)
        {
            var entry = index switch
            {
                0 => Now,
                1 => Now.AddHours(12),
                2 => Now.AddDays(1),
                _ => Now.AddDays(2)
            };
            await using var db = await CreateDb(
                new ParkingSessionRow
                {
                    Id = Guid.NewGuid(),
                    TenantId = Tenant,
                    SiteId = Site,
                    ReservationId = null,
                    AccountId = null,
                    OriginalPlate = "51A12345",
                    NormalizedPlate = "51A12345",
                    VehicleType = "CAR",
                    EntryTime = entry,
                    SessionStatus = "COMPLETED",
                    CreatedAt = entry
                });

            var rows = await new ParkingSessionRepository(db).ListInternalHistoryAsync(
                Account, "ALL", [period], CancellationToken.None);
            Assert.Equal(index == 1, rows.Count == 1);
        }
    }

    [Fact]
    public async Task UnsupportedRawPlate_IsNotAuthorized()
    {
        var period = new InternalRegistrationPeriod(
            Guid.Parse("60000000-0000-0000-0000-000000000002"),
            "51A12345", "CAR", Now.AddDays(-1), null);
        await using var db = await CreateDb(
            new ParkingSessionRow
            {
                Id = Guid.NewGuid(),
                TenantId = Tenant,
                SiteId = Site,
                OriginalPlate = "51A/12345",
                NormalizedPlate = "51A12345",
                VehicleType = "CAR",
                EntryTime = Now,
                SessionStatus = "COMPLETED",
                CreatedAt = Now
            });

        var rows = await new ParkingSessionRepository(db).ListInternalHistoryAsync(
            Account, "ALL", [period], CancellationToken.None);

        Assert.Empty(rows);
    }

    private static ParkingSessionRow CreateSession(Guid id, Guid reservationId, Guid accountId, DateTimeOffset entry) =>
        new()
        {
            Id = id,
            TenantId = Tenant,
            SiteId = Site,
            ReservationId = reservationId,
            AccountId = accountId,
            OriginalPlate = "51A12345",
            NormalizedPlate = "51A12345",
            VehicleType = "CAR",
            EntryTime = entry,
            SessionStatus = "COMPLETED",
            CreatedAt = entry
        };

    private static async Task<ReservationDbContext> CreateDb(params object[] rows)
    {
        var options = new DbContextOptionsBuilder<ReservationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new ReservationDbContext(options);
        db.AddRange(rows);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return db;
    }
}
