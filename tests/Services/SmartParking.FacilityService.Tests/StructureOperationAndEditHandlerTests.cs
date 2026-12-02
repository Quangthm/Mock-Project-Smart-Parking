using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.Usecases.Operations.Commands.ExecuteStructureOperation;
using SmartParking.FacilityService.Application.Usecases.Operations.Queries.GetStructureOperation;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Tests;

public sealed class StructureOperationAndEditHandlerTests
{
    private static ParkingStructure CreateSampleStructure()
    {
        var site = new ParkingStructure(new(Guid.NewGuid(), Guid.NewGuid(), "TEST_SITE", "Test Site", "123 Main St", 10.0m, 20.0m, true, 0));
        var zone = site.AddUnit(UnitType.ZONE, "Zone 1", maxCapacity: 5);
        site.AddSlot(zone, "A01", VehicleType.CAR);
        return site;
    }

    [Fact]
    public void StructureEditHandler_AppliesProfileUpdate()
    {
        var structure = CreateSampleStructure();
        var edit = new StructureEdit("profile", Code: "NEW_CODE", Name: "New Name", Address: "456 Oak St", Latitude: 11.5m, Longitude: 21.5m);

        StructureEditHandler.Apply(structure, edit);

        Assert.Equal("NEW_CODE", structure.Site.Code);
        Assert.Equal("New Name", structure.Site.Name);
        Assert.Equal("456 Oak St", structure.Site.Address);
    }

    [Fact]
    public void StructureEditHandler_AppliesActiveToggle()
    {
        var structure = CreateSampleStructure();
        var edit = new StructureEdit("active", Active: false);

        StructureEditHandler.Apply(structure, edit);

        Assert.False(structure.Site.IsActive);
    }

    [Fact]
    public void StructureEditHandler_AppliesRenameUnitAndCapacity()
    {
        var structure = CreateSampleStructure();
        var unitId = structure.Units[0].Id;

        StructureEditHandler.Apply(structure, new StructureEdit("renameUnit", ResourceId: unitId, Name: "Renamed Zone"));
        Assert.Equal("Renamed Zone", structure.Units[0].Name);

        StructureEditHandler.Apply(structure, new StructureEdit("capacity", ResourceId: unitId, Capacity: 10));
        Assert.Equal(10, structure.Units[0].MaxCapacity);
    }

    [Fact]
    public void StructureEditHandler_AppliesMoveAndConfigureSlot()
    {
        var structure = CreateSampleStructure();
        var zone2 = structure.AddUnit(UnitType.ZONE, "Zone 2", maxCapacity: 5);
        var slotId = structure.Slots[0].Id;

        StructureEditHandler.Apply(structure, new StructureEdit("moveSlot", ResourceId: slotId, UnitId: zone2, Code: "B01"));
        Assert.Equal("B01", structure.Slots[0].Code);
        Assert.Equal(zone2, structure.Slots[0].UnitId);

        StructureEditHandler.Apply(structure, new StructureEdit("configureSlot", ResourceId: slotId, VehicleType: VehicleType.MOTORCYCLE, SlotType: SlotType.STANDARD));
        Assert.Equal(VehicleType.MOTORCYCLE, structure.Slots[0].VehicleType);
        Assert.Equal(new[] { VehicleType.MOTORCYCLE }, structure.Slots[0].VehicleTypes);

        // Geometry and features are server-owned: non-null values are rejected instead of persisted.
        var geometry = Assert.Throws<StructureException>(() => StructureEditHandler.Apply(structure, new StructureEdit(
            "configureSlot", ResourceId: slotId, VehicleType: VehicleType.MOTORCYCLE, SlotType: SlotType.STANDARD, Coordinates3D: "{\"x\":1}")));
        Assert.Equal("INVALID_STRUCTURE", geometry.Code);
        Assert.Equal("Slot geometry comes from the lot's fixed 3D template.", geometry.Message);
    }

    [Fact]
    public void StructureEditHandler_AppliesBackupAndMarkBackup()
    {
        var structure = CreateSampleStructure();
        var slotId = structure.Slots[0].Id;

        StructureEditHandler.Apply(structure, new StructureEdit("backup", Capacity: 1, VehicleType: VehicleType.CAR));
        Assert.NotEmpty(structure.BackupPolicies);

        StructureEditHandler.Apply(structure, new StructureEdit("markBackup", ResourceId: slotId, Active: true));
        Assert.Equal("BACKUP", structure.Slots[0].ReservationState);
    }

    [Fact]
    public void StructureEditHandler_AppliesRemoveSlotAndRemoveUnit()
    {
        var structure = CreateSampleStructure();
        var slotId = structure.Slots[0].Id;
        var unitId = structure.Units[0].Id;

        StructureEditHandler.Apply(structure, new StructureEdit("removeSlot", ResourceId: slotId));
        Assert.Empty(structure.Slots);

        StructureEditHandler.Apply(structure, new StructureEdit("removeUnit", ResourceId: unitId));
        Assert.Empty(structure.Units);
    }

    [Fact]
    public void StructureEditHandler_AppliesRemovePath()
    {
        var structure = CreateSampleStructure();
        var zone2 = structure.AddUnit(UnitType.ZONE, "Zone 2", maxCapacity: 5);
        var pathId = structure.AddAccessPath("PATH_1", structure.Units[0].Id, zone2);

        StructureEditHandler.Apply(structure, new StructureEdit("removePath", ResourceId: pathId));
        Assert.Empty(structure.Paths);
    }

    [Fact]
    public void StructureEditHandler_ThrowsOnUnsupportedAction()
    {
        var structure = CreateSampleStructure();
        var ex = Assert.Throws<StructureException>(() =>
            StructureEditHandler.Apply(structure, new StructureEdit("invalid_action")));
        Assert.Equal("INVALID_STRUCTURE", ex.Code);
    }

    [Fact]
    public async Task ExecuteStructureOperationCommandHandler_ThrowsOnEmptyKeyOrUnsupportedAction()
    {
        var owner = new OwnerScope(Guid.NewGuid(), Guid.NewGuid());
        var siteId = Guid.NewGuid();
        var authorizer = new FakeAuthorizer();
        var store = new FakeOperationStore();
        var scopeResolver = new FakeScopeResolver(owner);
        var logger = NullLogger<ExecuteStructureOperationCommandHandler>.Instance;
        var handler = new ExecuteStructureOperationCommandHandler(scopeResolver, store, null!, authorizer, logger);

        await Assert.ThrowsAsync<StructureException>(() =>
            handler.Handle(new ExecuteStructureOperationCommand(siteId, Guid.Empty, new StructureEdit("removeSlot")), CancellationToken.None));

        await Assert.ThrowsAsync<StructureException>(() =>
            handler.Handle(new ExecuteStructureOperationCommand(siteId, Guid.NewGuid(), new StructureEdit("unknownAction")), CancellationToken.None));
    }

    [Fact]
    public async Task ExecuteStructureOperationCommandHandler_CommitsOwnerLocallyWithoutPlannerOrRemoteHold()
    {
        var owner = new OwnerScope(Guid.NewGuid(), Guid.NewGuid());
        var structure = new ParkingStructure(new(Guid.NewGuid(), owner.TenantId, "LOCAL", "Local Site", "123 Main St", null, null, true, 0));
        var zone = structure.AddUnit(UnitType.ZONE, "Zone 1", maxCapacity: 5);
        var slotId = structure.AddSlot(zone, "A01", VehicleType.CAR);

        var authorizer = new FakeAuthorizer();
        var store = new FakeOperationStore();
        var repo = new FakeStructureRepository(structure, store);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(BeginStructureEditCommand).Assembly));
        services.AddSingleton<IParkingStructureRepository>(repo);
        services.AddSingleton<IOwnerAuthorizer>(authorizer);
        services.AddSingleton<ISlotOperatorAuthorizer>(new FakeSlotOperatorAuthorizer());
        await using var sp = services.BuildServiceProvider();

        var handler = new ExecuteStructureOperationCommandHandler(
            new FakeScopeResolver(owner),
            store,
            sp.GetRequiredService<IMediator>(),
            authorizer,
            NullLogger<ExecuteStructureOperationCommandHandler>.Instance);

        var result = await handler.Handle(
            new ExecuteStructureOperationCommand(structure.Site.Id, Guid.NewGuid(), new StructureEdit("removeSlot", ResourceId: slotId)),
            CancellationToken.None);

        Assert.Equal("completed", result.Status);
        Assert.Empty(structure.Slots);
        Assert.Equal(1, repo.BeginCalls);
        Assert.Equal(1, repo.CommitCalls);
    }

    [Fact]
    public async Task ExecuteStructureOperationCommandHandler_ReplaysCompletedOperationWithoutMutatingAgain()
    {
        var owner = new OwnerScope(Guid.NewGuid(), Guid.NewGuid());
        var structure = CreateSampleStructure();
        var store = new FakeOperationStore { Existing = new StructureOperation(Guid.NewGuid(), structure.Site.Id, "completed", null, null) };
        var repo = new FakeStructureRepository(structure, store);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(BeginStructureEditCommand).Assembly));
        services.AddSingleton<IParkingStructureRepository>(repo);
        services.AddSingleton<IOwnerAuthorizer>(new FakeAuthorizer());
        services.AddSingleton<ISlotOperatorAuthorizer>(new FakeSlotOperatorAuthorizer());
        await using var sp = services.BuildServiceProvider();

        var handler = new ExecuteStructureOperationCommandHandler(
            new FakeScopeResolver(owner),
            store,
            sp.GetRequiredService<IMediator>(),
            new FakeAuthorizer(),
            NullLogger<ExecuteStructureOperationCommandHandler>.Instance);

        var result = await handler.Handle(
            new ExecuteStructureOperationCommand(structure.Site.Id, Guid.NewGuid(), new StructureEdit("active", Active: false)),
            CancellationToken.None);

        Assert.Equal("completed", result.Status);
        Assert.Equal(0, repo.BeginCalls);
        Assert.Equal(0, repo.CommitCalls);
    }

    [Fact]
    public async Task GetStructureOperationQueryHandler_ReadAsync_AuthorizesAndReturns()
    {
        var owner = new OwnerScope(Guid.NewGuid(), Guid.NewGuid());
        var siteId = Guid.NewGuid();
        var opId = Guid.NewGuid();
        var authorizer = new FakeAuthorizer();
        var store = new FakeOperationStore { Existing = new StructureOperation(opId, siteId, "completed", null, null) };
        var scopeResolver = new FakeScopeResolver(owner);
        var logger = NullLogger<GetStructureOperationQueryHandler>.Instance;
        var handler = new GetStructureOperationQueryHandler(scopeResolver, authorizer, store, logger);

        var result = await handler.Handle(new GetStructureOperationQuery(siteId, opId), CancellationToken.None);
        Assert.Equal(opId, result.Id);
        Assert.True(authorizer.WasAuthorized);
    }

    private sealed class FakeScopeResolver(OwnerScope scope) : IOwnerScopeResolver
    {
        public Task<OwnerScope> ResolveAsync(Guid? tenantId, CancellationToken cancellationToken, string requiredPermission = "PARKING_MANAGE")
            => Task.FromResult(scope);
    }

    private sealed class FakeAuthorizer : IOwnerAuthorizer
    {
        public bool WasAuthorized { get; private set; }
        public Task<bool> IsOwnerAsync(OwnerScope owner, CancellationToken cancellationToken)
        {
            WasAuthorized = true;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeSlotOperatorAuthorizer : ISlotOperatorAuthorizer
    {
        public Task<OwnerScope> ScopeAsync(Guid siteId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> IsAuthorizedAsync(OwnerScope actor, Guid siteId, CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class FakeStructureRepository(ParkingStructure structure, FakeOperationStore store) : IParkingStructureRepository
    {
        public int BeginCalls { get; private set; }
        public int CommitCalls { get; private set; }

        public Task<IReadOnlyList<SiteProfile>> ListAsync(OwnerScope owner, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<SiteProfile>>([structure.Site]);

        public Task<ParkingStructure> ReadAsync(OwnerScope owner, Guid siteId, CommitmentSnapshot? snapshot, CancellationToken cancellationToken)
            => Task.FromResult(structure);

        public Task<SiteProfile> CreateAsync(OwnerScope owner, SiteProfile site, CancellationToken cancellationToken)
            => Task.FromResult(site);

        public Task<IParkingStructureEdit> BeginEditAsync(OwnerScope owner, Guid siteId, Guid? operationId, CancellationToken cancellationToken)
        {
            BeginCalls++;
            return Task.FromResult<IParkingStructureEdit>(new FakeEdit(this, structure, store, operationId));
        }

        private sealed class FakeEdit(FakeStructureRepository ownerRepo, ParkingStructure structure, FakeOperationStore store, Guid? operationId) : IParkingStructureEdit
        {
            public ParkingStructure Structure => structure;
            public Task CommitAsync(Guid? markedSlot, string? reason, CancellationToken cancellationToken)
            {
                ownerRepo.CommitCalls++;
                if (operationId is { } opId)
                    store.Existing = new StructureOperation(opId, structure.Site.Id, "completed", null, null);
                return Task.CompletedTask;
            }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class FakeOperationStore : IStructureOperationStore
    {
        public StructureOperation? Existing { get; set; }
        public Task<IAsyncDisposable> LockAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult<IAsyncDisposable>(new DummyLock());
        public Task<StructureOperation> BeginAsync(OwnerScope owner, Guid site, Guid key, StructureEdit edit, CancellationToken cancellationToken)
        {
            Existing ??= new StructureOperation(key, site, "pending", null, null);
            return Task.FromResult(Existing);
        }
        public Task<StructureOperation> UpdateAsync(OwnerScope owner, Guid id, string status, string? reason, string? impact, CancellationToken cancellationToken)
            => Task.FromResult(new StructureOperation(id, Guid.NewGuid(), status, reason, impact));
        public Task<StructureOperation> ReadAsync(OwnerScope owner, Guid site, Guid id, CancellationToken cancellationToken)
            => Task.FromResult(Existing ?? new StructureOperation(id, site, "completed", null, null));

        private sealed class DummyLock : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
