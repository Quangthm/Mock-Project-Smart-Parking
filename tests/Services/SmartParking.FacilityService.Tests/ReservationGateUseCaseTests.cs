using FluentValidation;
using MediatR;
using SmartParking.OperationService.Application.Discovery;
using static SmartParking.FacilityService.Tests.GateTestRepositories;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.OperationService.Application;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Application.Usecase.ReservationGate;
using SmartParking.OperationService.Application.Usecase.ParkingSessions.Queries.InternalParkingHistory;
using SmartParking.OperationService.Application.DTOs;
using SmartParking.Contracts.Audit;
using SmartParking.OperationService.Domain;
using SmartParking.OperationService.Domain.Entities;

using OperationsUnitOfWork = SmartParking.OperationService.Application.Common.Interfaces.Persistence.IUnitOfWork;
using OperationsUnitOfWorkTransaction = SmartParking.OperationService.Application.Common.Interfaces.Persistence.IUnitOfWorkTransaction;

namespace SmartParking.FacilityService.Tests;

public sealed class ReservationGateUseCaseTests
{
    [Fact]
    public async Task MediatorRejectsInvalidInputBeforeIdentityOrPersistence()
    {
        var data = new GateTestRepositories();
        using var services = CreateServices(data);
        var mediator = services.GetRequiredService<IMediator>();
        await Assert.ThrowsAsync<ValidationException>(() => mediator.Send(new CheckInWalkInCommand(data.Site, "!", "http://invalid", "HELICOPTER")));
        Assert.Empty(data.Calls);
    }

    [Fact]
    public async Task WalkInAcquiresGuardBeforeReadAndCommitsOnce()
    {
        var data = new GateTestRepositories();
        using var services = CreateServices(data);
        var result = await services.GetRequiredService<IMediator>().Send(new CheckInWalkInCommand(data.Site, "29A-12345", null, "CAR"));
        Assert.Equal("29A12345", data.Session!.NormalizedPlate);
        Assert.Equal(data.Session.Id, result.Id);
        Assert.Null(result.SlotId);
        Assert.Null(data.Session.LocationScannedAt);
        Assert.Null(data.Allocation);
        Assert.Equal(new[] { "identity", "begin", "plate-guard", "guard", "active-read", "add-session", "audit", "save", "commit" }, data.Calls);
    }

    [Theory]
    [InlineData("empty", "NO_AVAILABLE_SLOT")]
    [InlineData("occupied", "NO_AVAILABLE_SLOT")]
    [InlineData("backup", "NO_AVAILABLE_SLOT")]
    [InlineData("restricted", "NO_AVAILABLE_SLOT")]
    [InlineData("unknown", "OCCUPANCY_RECONCILIATION_REQUIRED")]
    [InlineData("race", "CAPACITY_UNAVAILABLE")]
    [InlineData("stale", "DEPENDENCY_UNAVAILABLE")]
    public async Task ScanRejectsUnprovenOrUnavailableBay(string mode, string code)
    {
        var data = new GateTestRepositories();
        var bay = EmptyBay(Guid.NewGuid());
        data.Resources = mode == "empty" ? [] : [bay with {
            ActuallyOccupied = mode == "unknown" ? null : mode == "occupied",
            Eligible = mode != "restricted", FixedBackup = mode == "backup" }];
        data.VacancyChanged = mode == "race";
        data.StructureAge = mode == "stale" ? TimeSpan.FromMinutes(5) : TimeSpan.Zero;
        using var services = CreateServices(data);
        var mediator = services.GetRequiredService<IMediator>();
        var session = await mediator.Send(new CheckInWalkInCommand(data.Site, "29A12345", null, "CAR"));
        data.Calls.Clear();
        var error = await Assert.ThrowsAsync<ReservationGateException>(() => mediator.Send(new ScanParkingSessionCommand(data.Site, session.Id)));
        Assert.Equal(code, error.Code);
        Assert.Null(data.Session!.CurrentSlotId);
        Assert.DoesNotContain("save", data.Calls);
        Assert.DoesNotContain("commit", data.Calls);
    }

    [Fact]
    public async Task ScanUsesGuardedPhysicalVacancyAndReplaysTheCommittedSession()
    {
        var data = new GateTestRepositories();
        var eligible = EmptyBay(Guid.NewGuid()) with { AdvanceProtection = true, EffectiveAllocation = true, GenerallyAvailable = false };
        data.Resources = [EmptyBay(Guid.NewGuid()) with { ActuallyOccupied = true }, eligible];
        using var services = CreateServices(data);
        var mediator = services.GetRequiredService<IMediator>();
        var session = await mediator.Send(new CheckInWalkInCommand(data.Site, "29A12345", null, "CAR"));
        data.Calls.Clear();
        var scan = new ScanParkingSessionCommand(data.Site, session.Id);
        var forbidden = await Assert.ThrowsAsync<ReservationGateException>(() => mediator.Send(scan with { SiteId = Guid.NewGuid() }));
        Assert.Equal(403, forbidden.StatusCode);
        var result = await mediator.Send(scan);
        Assert.Equal(eligible.SlotId, result.CurrentSlotId);
        Assert.Equal(result, await mediator.Send(scan));
        Assert.Single(data.Calls, c => c == "commit");
        Assert.Single(data.Calls, c => c == "structure");
    }

    [Fact]
    public async Task CanonicalCurrentCalculationFeedsScanEvenWhenGeneralAvailabilityIsZero()
    {
        var now = DateTimeOffset.UtcNow;
        var protectedBay = Guid.NewGuid();
        var occupied = Guid.NewGuid();
        var data = new GateTestRepositories
        {
            Resources = [EmptyBay(protectedBay), EmptyBay(occupied)],
            Bookings = [new(Guid.NewGuid(), protectedBay, now.AddMinutes(5), now.AddHours(1),
                AcceptedProtection: TimeSpan.FromMinutes(15))],
            Visits = [new(Guid.NewGuid(), null, occupied, now.AddHours(-1))]
        };
        using var services = CreateServices(data);
        var mediator = services.GetRequiredService<IMediator>();
        var session = await mediator.Send(new CheckInWalkInCommand(data.Site, "29A12345", null, "CAR"));
        var placed = await mediator.Send(new ScanParkingSessionCommand(data.Site, session.Id));
        Assert.Equal(protectedBay, placed.CurrentSlotId);
    }

    [Fact]
    public async Task SaveFailurePreventsScanCommit()
    {
        var data = new GateTestRepositories { Resources = [EmptyBay(Guid.NewGuid())] };
        using var services = CreateServices(data);
        var mediator = services.GetRequiredService<IMediator>();
        var session = await mediator.Send(new CheckInWalkInCommand(data.Site, "29A12345", null, "CAR"));
        data.Calls.Clear();
        data.FailSave = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Send(new ScanParkingSessionCommand(data.Site, session.Id)));
        Assert.DoesNotContain("commit", data.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BlockedFacilityReadDisposesScanTransactionWithoutPlacement(bool cancelCaller)
    {
        var data = ReservationFixture("RESERVED");
        var allocation = data.Allocation!;
        data.Resources = [EmptyBay(allocation.SlotId)];
        using var services = CreateServices(data);
        var mediator = services.GetRequiredService<IMediator>();
        await mediator.Send(new CheckInReservationCommand(data.Site, allocation.ReservationId!.Value, "29A12345", null));
        var session = data.Session!;
        var version = session.Version;
        var disposed = data.DisposedTransactions;
        data.Calls.Clear();

        using var caller = new CancellationTokenSource();
        data.WaitForStructure = token =>
        {
            if (cancelCaller) caller.Cancel();
            return Task.Delay(Timeout.InfiniteTimeSpan, token);
        };
        var scan = mediator.Send(new ScanParkingSessionCommand(data.Site, session.Id), caller.Token)
            .WaitAsync(TimeSpan.FromSeconds(10));
        if (cancelCaller)
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scan);
        else
        {
            var failure = await Assert.ThrowsAsync<DiscoveryFailure>(() => scan);
            Assert.Equal((504, "DEPENDENCY_TIMEOUT"), (failure.Status, failure.Code));
        }
        Assert.Equal(new[] { "identity", "begin", "plate-guard", "guard", "structure" }, data.Calls);
        Assert.Equal(disposed + 1, data.DisposedTransactions);
        Assert.Null(session.CurrentSlotId);
        Assert.Null(session.LocationScannedAt);
        Assert.Equal(version, session.Version);
        Assert.Equal("RESERVED", allocation.AllocationStatus);
        Assert.Null(allocation.ParkingSessionId);
    }

    [Fact]
    public async Task DuplicateVehicleDoesNotWriteOrCommit()
    {
        var data = new GateTestRepositories { AlreadyInside = true };
        using var services = CreateServices(data);
        var error = await Assert.ThrowsAsync<ReservationGateException>(() => services.GetRequiredService<IMediator>()
            .Send(new CheckInWalkInCommand(data.Site, "29A-12345", null, "CAR")));
        Assert.Equal("VEHICLE_ALREADY_INSIDE", error.Code);
        Assert.DoesNotContain("save", data.Calls);
        Assert.DoesNotContain("commit", data.Calls);
    }

    [Theory]
    [InlineData("CONFIRMED", null, 0)]
    [InlineData("CONFIRMED", "RESERVED", 0)]
    [InlineData("ALLOCATED", "RESERVED", 0)]
    [InlineData("CONFIRMED", "RESERVED", 2)]
    [InlineData("CONFIRMED", "RESERVED", -2)]
    [InlineData("CONFIRMED", "RELEASED", 0)]
    public async Task ReservationArrivalRecordsOnlyGateEvidence(string state, string? allocationStatus, int offsetHours)
    {
        var data = ReservationFixture(allocationStatus, offsetHours);
        var reservation = data.Reservation!;
        reservation.Status = state;
        using var services = CreateServices(data);
        const string image = "data:image/png;base64,AQ==";
        var result = await services.GetRequiredService<IMediator>().Send(
            new CheckInReservationCommand(data.Site, reservation.Id, "29A12345", image));

        Assert.Equal(reservation.Id, result.Id);
        Assert.Equal("PARKING", reservation.Status);
        var session = Assert.IsType<ParkingSessionRow>(data.Session);
        Assert.Equal("ACTIVE", session.SessionStatus);
        Assert.Equal(reservation.Id, session.ReservationId);
        Assert.Equal(image, session.EntryImageUrl);
        Assert.Equal(session.EntryTime, Assert.Single(data.Events).OccurredAt);
        Assert.Null(session.CurrentSlotId);
        Assert.Null(session.LocationScannedAt);
        Assert.Null(data.Allocation?.ParkingSessionId);
        Assert.Equal(allocationStatus, data.Allocation?.AllocationStatus);
        Assert.DoesNotContain("read-allocations", data.Calls);
        Assert.DoesNotContain("claim-slot", data.Calls);
        Assert.Contains("commit", data.Calls);
    }

    [Theory]
    [InlineData("CANCELLED", "29A12345", "INVALID_RESERVATION_STATE")]
    [InlineData("PARKING", "29A12345", "INVALID_RESERVATION_STATE")]
    [InlineData("CONFIRMED", "29A54321", "PLATE_MISMATCH")]
    public async Task ReservationArrivalPreservesStateAndPlateGuards(string state, string plate, string code)
    {
        var data = ReservationFixture();
        data.Reservation!.Status = state;
        using var services = CreateServices(data);
        var error = await Assert.ThrowsAsync<GateTransitionException>(() => services.GetRequiredService<IMediator>()
            .Send(new CheckInReservationCommand(data.Site, data.Reservation.Id, plate, null)));
        Assert.Equal(code, error.Code);
        Assert.Equal(state, data.Reservation.Status);
        Assert.Null(data.Session);
        Assert.DoesNotContain("save", data.Calls);
    }

    [Theory]
    [InlineData("duplicate", "VEHICLE_ALREADY_INSIDE")]
    [InlineData("unauthorized", "SITE_ACCESS_DENIED")]
    [InlineData("other-site", "RESERVATION_NOT_FOUND")]
    [InlineData("other-tenant", "RESERVATION_NOT_FOUND")]
    public async Task ReservationArrivalPreservesAccessAndDuplicateGuards(string scenario, string code)
    {
        var data = ReservationFixture();
        data.AlreadyInside = scenario == "duplicate";
        if (scenario == "other-site") data.Reservation!.SiteId = Guid.NewGuid();
        if (scenario == "other-tenant") data.Reservation!.TenantId = Guid.NewGuid();
        var site = scenario == "unauthorized" ? Guid.NewGuid() : data.Site;
        using var services = CreateServices(data);
        var error = await Assert.ThrowsAsync<ReservationGateException>(() => services.GetRequiredService<IMediator>()
            .Send(new CheckInReservationCommand(site, data.Reservation!.Id, "29A12345", null)));
        Assert.Equal(code, error.Code);
        Assert.Equal("CONFIRMED", data.Reservation!.Status);
        Assert.Null(data.Session);
        Assert.DoesNotContain("commit", data.Calls);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public async Task ReservationScanAndDepartureKeepExpectedAndActualSlotsSeparate(
        bool allocated, bool scan, bool different)
    {
        var data = ReservationFixture(allocated ? "RESERVED" : null);
        var reservation = data.Reservation!;
        var expected = reservation.TargetSlotId!.Value;
        var actual = different ? Guid.NewGuid() : expected;
        using var services = CreateServices(data);
        var mediator = services.GetRequiredService<IMediator>();
        await mediator.Send(new CheckInReservationCommand(data.Site, reservation.Id, "29A12345", null));
        var session = data.Session!;
        if (scan)
        {
            data.Resources = [EmptyBay(actual)];
            var result = await mediator.Send(new ScanParkingSessionCommand(data.Site, reservation.Id));
            Assert.Equal(actual, result.CurrentSlotId);
            Assert.Equal(actual, session.CurrentSlotId);
            Assert.NotNull(session.LocationScannedAt);
            if (allocated)
            {
                Assert.Equal(expected, data.Allocation!.SlotId);
                Assert.Equal(different ? "RESERVED" : "OCCUPIED", data.Allocation.AllocationStatus);
                Assert.Equal(different ? (Guid?)null : session.Id, data.Allocation.ParkingSessionId);
            }
        }
        await mediator.Send(new CheckOutReservationCommand(data.Site, reservation.Id, "29A12345", null));
        Assert.Equal("COMPLETED", reservation.Status);
        Assert.NotNull(session.ExitTime);
        Assert.Equal(scan ? actual : (Guid?)null, session.CurrentSlotId);
        Assert.Equal(allocated ? "RELEASED" : null, data.Allocation?.AllocationStatus);
        var writes = data.Calls.Count(x => x == "save");
        await mediator.Send(new CheckOutReservationCommand(data.Site, reservation.Id, "29A12345", null));
        Assert.Equal(writes, data.Calls.Count(x => x == "save"));
        Assert.Equal(2, data.Events.Count);
        Assert.All(data.Events, e => Assert.Equal(reservation.Id, e.ReservationId));
    }

    [Theory]
    [InlineData("own", "RELEASED")]
    [InlineData("other-reservation", "RESERVED")]
    [InlineData("other-session", "RESERVED")]
    public async Task PaidDepartureReleasesOnlyOwnedAllocations(string owner, string finalStatus)
    {
        var data = ReservationFixture("RESERVED");
        if (owner == "other-session") data.Allocation!.ParkingSessionId = Guid.NewGuid();
        if (owner == "other-reservation") data.Allocation!.ReservationId = Guid.NewGuid();
        using var services = CreateServices(data);
        var mediator = services.GetRequiredService<IMediator>();
        var id = data.Reservation!.Id;
        await mediator.Send(new CheckInReservationCommand(data.Site, id, "29A12345", null));
        var order = Guid.NewGuid();
        data.Session!.AwaitCheckoutPayment(order);
        await mediator.Send(new SimulatePaidGateDepartureCommand(data.Tenant, data.Site, "RESERVATION", id,
            order, data.Session.EntryTime.AddMinutes(5)));
        Assert.Equal(finalStatus, data.Allocation!.AllocationStatus);
        Assert.Equal("COMPLETED", data.Reservation.Status);
        Assert.Equal("COMPLETED", data.Session.SessionStatus);
    }

    private static GateTestRepositories ReservationFixture(string? allocationStatus = null, int offsetHours = 0)
    {
        var data = new GateTestRepositories();
        var now = DateTimeOffset.UtcNow;
        var reservation = data.Reservation = new()
        {
            Id = Guid.NewGuid(), TenantId = data.Tenant, SiteId = data.Site, Status = "CONFIRMED",
            OriginalPlate = "29A-12345", VehicleType = "CAR", TargetSlotId = Guid.NewGuid(),
            ExpectedStartTime = now.AddHours(-1), ExpectedEndTime = now.AddHours(1)
        };
        if (allocationStatus != null)
            data.Allocation = new()
            {
                Id = Guid.NewGuid(), TenantId = data.Tenant, SiteId = data.Site, ReservationId = reservation.Id,
                SlotId = reservation.TargetSlotId.Value, AllocationStatus = allocationStatus,
                AllocatedStartTime = now.AddHours(offsetHours - 1), AllocatedEndTime = now.AddHours(offsetHours + 1)
            };
        return data;
    }

    [Fact]
    public async Task BoundCheckoutPaymentRecordsSettlementAndSimulatesDepartureAtEventTime()
    {
        var data = new GateTestRepositories();
        using var services = CreateServices(data);
        var mediator = services.GetRequiredService<IMediator>();
        var walkIn = await mediator.Send(new CheckInWalkInCommand(data.Site, "29A12345", null, "CAR"));
        var slotId = Guid.NewGuid();
        data.Resources = [EmptyBay(slotId)];
        await mediator.Send(new ScanParkingSessionCommand(data.Site, walkIn.Id));
        data.Calls.Clear();
        var session = data.Session!;
        Assert.Equal(slotId, session.CurrentSlotId);
        Assert.Null(data.Allocation);
        var orderId = Guid.NewGuid();
        session.AwaitCheckoutPayment(orderId);
        var occurredAt = session.LocationScannedAt!.Value.AddMinutes(10);
        var payment = new SimulatePaidGateDepartureCommand(data.Tenant, data.Site, "PARKING_SESSION", walkIn.Id, orderId, occurredAt);
        await mediator.Send(payment with { PaymentOrderId = Guid.NewGuid() });
        Assert.Null(session.ExitTime);
        Assert.Null(session.CheckoutPaidAt);
        Assert.DoesNotContain("queue-snapshot", data.Calls);

        await mediator.Send(payment);
        Assert.Equal(occurredAt, session.CheckoutPaidAt);
        Assert.Equal(occurredAt, session.ExitTime);
        Assert.Equal("COMPLETED", session.SessionStatus);
        Assert.Null(data.Allocation);
        Assert.Equal(new[] { "queue-snapshot", "save", "commit" }, data.Calls.TakeLast(3));

        await mediator.Send(payment with { OccurredAt = occurredAt.AddMinutes(1) });
        Assert.Equal(occurredAt, session.ExitTime);
    }

    [Fact]
    public async Task AuditCaptureFailurePreventsSaveAndCommit()
    {
        var data = new GateTestRepositories { FailAudit = true };
        using var services = CreateServices(data);
        var error = await Assert.ThrowsAsync<ReservationGateException>(() => services.GetRequiredService<IMediator>()
            .Send(new CheckInWalkInCommand(data.Site, "29A12345", null, "CAR")));
        Assert.Equal(503, error.StatusCode);
        Assert.DoesNotContain("save", data.Calls);
        Assert.DoesNotContain("commit", data.Calls);
    }

    [Fact]
    public void DomainRejectsDepartureBeforeEntryAndMismatchedPlate()
    {
        var session = new ParkingSessionRow { EntryTime = DateTimeOffset.UtcNow, SessionStatus = "ACTIVE" };
        Assert.Throws<GateTransitionException>(() => session.RecordDeparture(session.EntryTime.AddSeconds(-1), null));
        Assert.Null(session.ExitTime);
        Assert.Throws<GateTransitionException>(() => GateRules.VerifyPlate("29A12345", "29A54321"));
    }

    private static ServiceProvider CreateServices(GateTestRepositories data)
    {
        var services = new ServiceCollection();
        services.AddLogging(); services.AddApplicationServices(); services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IOperatorIdentityClient>(data); services.AddSingleton<IOperationsConcurrency>(data);
        services.AddSingleton<OperationsUnitOfWork>(data); services.AddSingleton<IReservationRepository>(data);
        services.AddSingleton<IParkingSessionRepository>(data); services.AddSingleton<ISlotAllocationRepository>(data);
        services.AddSingleton<IOperationsAuditPublisher>(data);
        services.AddSingleton(new DiscoveryPolicy(false, TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(5)));
        services.AddSingleton<IDiscoveryOwners>(data);
        services.AddSingleton<IDiscoveryCapacityBatchReader>(data);
        services.AddSingleton<IOccupancyOutboxStore>(data);
        return services.BuildServiceProvider();
    }

    private sealed class FakeRepositories : IReservationRepository, IParkingSessionRepository, ISlotAllocationRepository,
        IOperationsAuditPublisher, IOperatorIdentityClient, IOperationsConcurrency, OperationsUnitOfWork, OperationsUnitOfWorkTransaction, IOperatorGateSlotClaims
    {
        public Guid Site { get; } = Guid.NewGuid();
        public Guid Tenant { get; } = Guid.NewGuid();
        public List<string> Calls { get; } = [];
        public ReservationRow? Reservation;
        public ParkingSessionRow? Session;
        public SlotAllocationRow? Allocation;
        public bool AlreadyInside;
        public bool FailAudit;
        public Task<OperatorSiteScope> RequireSiteAsync(Guid site, CancellationToken ct) { Calls.Add("identity"); return Task.FromResult(new OperatorSiteScope(Guid.NewGuid(), Tenant, Site)); }
        public Task<OperatorSiteScope> AuthorizeSiteAsync(Guid site, string bearerToken, CancellationToken ct) => RequireSiteAsync(site, ct);
        public Task LockSiteAsync(Guid site, CancellationToken ct) { Calls.Add("guard"); return Task.CompletedTask; }
        public Task LockVehicleAsync(string id, CancellationToken ct)
        {
            Assert.Equal(GateRules.NormalizePlate(id), id);
            Assert.True(Calls.LastIndexOf("guard") < Calls.LastIndexOf("begin"));
            Calls.Add("plate-guard");
            return Task.CompletedTask;
        }
        public Task<OperationsUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct) { Calls.Add("begin"); return Task.FromResult<OperationsUnitOfWorkTransaction>(this); }
        public Task<int> SaveChangesAsync(CancellationToken ct = default) { Calls.Add("save"); return Task.FromResult(1); }
        public Task CommitAsync(CancellationToken ct) { Calls.Add("commit"); return Task.CompletedTask; }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public Task<IOperatorGateSlotLease> ClaimAvailableAsync(Guid tenantId, Guid siteId, string vehicleType,
            Guid? preferredSlotId, Guid? targetUnitId, bool allowReservedSlot, CancellationToken ct) =>
            Task.FromResult<IOperatorGateSlotLease>(new SlotLease(new ClaimedParkingSlot(preferredSlotId!.Value, "A01", vehicleType)));
        public Task ReleaseAsync(Guid tenantId, Guid siteId, Guid slotId, CancellationToken ct)
        {
            Calls.Add("release-slot");
            return Task.CompletedTask;
        }
        private sealed class SlotLease(ClaimedParkingSlot slot) : IOperatorGateSlotLease
        {
            public ClaimedParkingSlot Slot => slot;
            public void Commit() { }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        public IReservationRepository Reservations => this;
        public IParkingSessionRepository ParkingSessions => this;
        public ISlotAllocationRepository SlotAllocations => this;
        Task<ReservationRow?> IReservationRepository.FindForUpdateAsync(Guid tenant, Guid site, Guid id, CancellationToken ct) => Task.FromResult(Reservation);
        Task<ParkingSessionRow?> IParkingSessionRepository.FindForUpdateAsync(Guid tenant, Guid site, Guid id, CancellationToken ct) =>
            Task.FromResult(Session?.Id == id ? Session : null);
        public Task<bool> HasActivePlateAsync(Guid tenant, Guid site, string plate, CancellationToken ct) { Calls.Add("active-read"); return Task.FromResult(AlreadyInside); }
        public Task<ParkingSessionRow?> FindByReservationAsync(Guid tenant, Guid site, Guid id, bool active, CancellationToken ct) =>
            Task.FromResult(Session is not null && Session.ReservationId == id && (Session.ExitTime is null) == active ? Session : null);
        public Task<SlotAllocationRow?> FindReservedAsync(Guid tenant, Guid site, Guid id, CancellationToken ct) => Task.FromResult(Allocation);
        public Task<IReadOnlyList<SlotAllocationRow>> FindActiveForSessionAsync(Guid tenant, Guid site, Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<SlotAllocationRow>>(Allocation is { AllocationStatus: "RESERVED" or "OCCUPIED" } ? [Allocation] : []);
        public Task<IReadOnlyList<SlotAllocationRow>> FindActiveForVisitAsync(Guid tenant, Guid site, Guid sessionId, Guid? reservationId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<SlotAllocationRow>>(Allocation is { AllocationStatus: "RESERVED" or "OCCUPIED" } ? [Allocation] : []);
        public Task AddAsync(ParkingSessionRow row, CancellationToken ct) { Calls.Add("add-session"); Session = row; return Task.CompletedTask; }
        public Task AddAsync(ReservationRow row, CancellationToken ct) { Reservation = row; return Task.CompletedTask; }
        public Task AddAsync(SlotAllocationRow row, CancellationToken ct) { Allocation = row; return Task.CompletedTask; }
        public List<OperationsGateAuditV1> Events { get; } = [];
        public Task PublishAsync(OperationsGateAuditV1 row, CancellationToken ct)
        {
            if (FailAudit) throw new ReservationGateException(503, "AUDIT_PUBLISHING_UNAVAILABLE", "Audit is unavailable.");
            Calls.Add("audit"); Events.Add(row); return Task.CompletedTask;
        }
        public void Remove(ReservationRow row) => throw new NotSupportedException();
        public void Remove(ParkingSessionRow row) => throw new NotSupportedException();
        public void Remove(SlotAllocationRow row) => throw new NotSupportedException();
        public Task<IReadOnlyList<ReservationGateEntry>> ListAsync(Guid tenant, Guid site, CancellationToken ct) => Task.FromResult<IReadOnlyList<ReservationGateEntry>>([]);
        public Task<ReservationGateEntry?> FindAsync(Guid tenant, Guid site, string query, CancellationToken ct) => Task.FromResult<ReservationGateEntry?>(null);
        public Task<ReservationGateEntry?> FindByIdAsync(Guid tenant, Guid site, Guid id, CancellationToken ct) => Task.FromResult<ReservationGateEntry?>(new(id, Guid.NewGuid(), site, "site", Allocation?.SlotId, "Unassigned", "29A12345", Reservation!.Status,
            null, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1), null, null, null, null, DateTimeOffset.UtcNow));
        public Task<IReadOnlyList<ParkingSessionHistoryEntry>> ListSessionsAsync(Guid tenant, Guid site, CancellationToken ct) => Task.FromResult<IReadOnlyList<ParkingSessionHistoryEntry>>([]);
        public Task<IReadOnlyList<InternalParkingHistorySession>> ListInternalHistoryAsync(
            Guid accountId, string? statusFilter, IReadOnlyList<InternalRegistrationPeriod> periods,
            CancellationToken ct) => Task.FromResult<IReadOnlyList<InternalParkingHistorySession>>([]);
        public Task<WalkInParkingSession?> FindActiveWalkInAsync(Guid tenant, Guid site, string plate, CancellationToken ct) => Task.FromResult<WalkInParkingSession?>(null);
    }
}
