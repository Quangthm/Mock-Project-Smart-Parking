using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.Common.Security;
using SmartParking.FacilityService.Domain;
using ReservationDomain = SmartParking.OperationService.Domain;

namespace SmartParking.FacilityService.Tests;

public sealed class ApplicationWorkflowTests
{
    [Fact]
    public async Task AssignedOperatorLayoutReadsWithoutCreatingAnEditHold()
    {
        var fixture = new WorkflowFixture();
        var handler = new SmartParking.FacilityService.Application.Usecases.Layout.Queries.GetOperatorLayout.GetOperatorLayoutQueryHandler(
            fixture, fixture, fixture, Microsoft.Extensions.Logging.Abstractions.NullLogger<SmartParking.FacilityService.Application.Usecases.Layout.Queries.GetOperatorLayout.GetOperatorLayoutQueryHandler>.Instance);
        var result = await handler.Handle(new SmartParking.FacilityService.Application.Usecases.Layout.Queries.GetOperatorLayout.GetOperatorLayoutQuery(fixture.SiteId), CancellationToken.None);
        Assert.Equal(fixture.Structure.Site, result.Site);
        Assert.Equal(new[] { "site-scope", "snapshot" }, fixture.Events);
    }

    [Fact]
    public async Task UnassignedOperatorCannotReadSnapshotOrLayout()
    {
        var fixture = new WorkflowFixture { Authorized = false };
        var handler = new SmartParking.FacilityService.Application.Usecases.Layout.Queries.GetOperatorLayout.GetOperatorLayoutQueryHandler(
            fixture, fixture, fixture, Microsoft.Extensions.Logging.Abstractions.NullLogger<SmartParking.FacilityService.Application.Usecases.Layout.Queries.GetOperatorLayout.GetOperatorLayoutQueryHandler>.Instance);
        var error = await Assert.ThrowsAsync<StructureException>(() =>
            handler.Handle(new SmartParking.FacilityService.Application.Usecases.Layout.Queries.GetOperatorLayout.GetOperatorLayoutQuery(fixture.SiteId), CancellationToken.None));
        Assert.Equal("FORBIDDEN", error.Code);
        Assert.Equal(new[] { "site-scope" }, fixture.Events);
    }

    [Fact]
    public async Task BackupReleaseCommitsLocallyWithoutRemoteSync()
    {
        var fixture = new WorkflowFixture();
        fixture.Structure.MarkBackup(fixture.SlotId, true);
        await fixture.Service.SetOperationalBackupAsync(fixture.Owner, fixture.SiteId, fixture.SlotId, false, "Released", CancellationToken.None);
        Assert.Null(Assert.Single(fixture.Structure.Slots).ReservationState);
        Assert.Equal(new[] { "operator-authorize", "begin", "commit", "dispose-edit" }, fixture.Events);
    }

    [Fact]
    public async Task EditCommitsLocallyWithoutRemoteAcquireOrRelease()
    {
        var fixture = new WorkflowFixture();
        await fixture.Service.ChangeAsync(fixture.Owner, fixture.SiteId,
            structure => structure.RemoveSlot(fixture.SlotId));

        Assert.Equal(new[] { "authorize", "begin", "commit", "dispose-edit" }, fixture.Events);
        Assert.Empty(fixture.Structure.Slots);
    }

    [Fact]
    public async Task DomainRejectionNeverCommitsAndDisposesEditTransaction()
    {
        var fixture = new WorkflowFixture();
        var error = await Assert.ThrowsAsync<StructureException>(() =>
            fixture.Service.ChangeAsync(fixture.Owner, fixture.SiteId,
                structure => structure.RemoveSlot(Guid.NewGuid())));

        Assert.Equal("SLOT_NOT_FOUND", error.Code);
        Assert.Equal(new[] { "authorize", "begin", "dispose-edit" }, fixture.Events);
        Assert.DoesNotContain("commit", fixture.Events);
    }

    [Fact]
    public async Task AuthorizationFailureNeverBeginsLocalEdit()
    {
        var fixture = new WorkflowFixture { Authorized = false };
        var error = await Assert.ThrowsAsync<StructureException>(() =>
            fixture.Service.ChangeAsync(fixture.Owner, fixture.SiteId, structure => structure.RemoveSlot(fixture.SlotId)));

        Assert.Equal("FORBIDDEN", error.Code);
        Assert.Equal(new[] { "authorize" }, fixture.Events);
        Assert.DoesNotContain("begin", fixture.Events);
    }

    [Fact]
    public async Task OperationalBackupRequiresReasonBeforeAuthorizingOrOpeningEdit()
    {
        var fixture = new WorkflowFixture();
        var error = await Assert.ThrowsAsync<StructureException>(() =>
            fixture.Service.MarkOperationalBackupAsync(
                fixture.Owner, fixture.SiteId, fixture.SlotId, "   ", CancellationToken.None));

        Assert.Equal("INVALID_STRUCTURE", error.Code);
        Assert.Empty(fixture.Events);
    }

    [Fact]
    public void ReservationRejectsInvalidOrDuplicateCapacityPools()
    {
        var invalidBackup = new ReservationDomain.EditOutcome(true, [], [],
            [new(null, "CAR", 1, 2)]);
        var duplicates = new ReservationDomain.EditOutcome(true, [], [],
            [new(null, "CAR", 1), new(null, "CAR", 2)]);
        var nullEntry = new ReservationDomain.EditOutcome(true, [], [], [null!]);

        Assert.Throws<ReservationDomain.InvalidStructureEditException>(() =>
            ReservationDomain.StructureEditPolicy.ValidateOutcome(invalidBackup));
        Assert.Throws<ReservationDomain.InvalidStructureEditException>(() =>
            ReservationDomain.StructureEditPolicy.ValidateOutcome(duplicates));
        Assert.Throws<ReservationDomain.InvalidStructureEditException>(() =>
            ReservationDomain.StructureEditPolicy.ValidateOutcome(nullEntry));
    }

    private sealed class StructureWorkflowTestHelper(StructureEditHandlers unitOfWork)
    {
        public async Task ChangeAsync(OwnerScope owner, Guid siteId, Action<ParkingStructure> change)
        {
            await using var session = await unitOfWork.BeginEditAsync(owner, siteId, CancellationToken.None);
            change(session.Structure);
            await session.CommitAsync(CancellationToken.None);
        }

        public async Task SetOperationalBackupAsync(
            OwnerScope owner, Guid siteId, Guid slotId, bool active, string reason, CancellationToken ct)
        {
            await using var session = await unitOfWork.BeginEditAsync(owner, siteId, ct, markedSlot: slotId, reason: reason);
            session.Structure.MarkBackup(slotId, active);
            await session.CommitAsync(ct);
        }

        public Task MarkOperationalBackupAsync(
            OwnerScope owner, Guid siteId, Guid slotId, string reason, CancellationToken ct)
            => SetOperationalBackupAsync(owner, siteId, slotId, true, reason, ct);
    }

    private sealed class WorkflowFixture :
        IOwnerAuthorizer, ISlotOperatorAuthorizer, IOperatorSiteAuthorizer, IStructureCommitments, IParkingStructureRepository
    {
        public List<string> Events { get; } = [];
        public OwnerScope Owner { get; } = new(Guid.NewGuid(), Guid.NewGuid());
        public Guid SiteId { get; } = Guid.NewGuid();
        public Guid SlotId { get; }
        public ParkingStructure Structure { get; }
        public StructureEditHandlers UnitOfWork { get; }
        public StructureWorkflowTestHelper Service { get; }
        public bool Authorized { get; set; } = true;

        public WorkflowFixture()
        {
            Structure = new(new(SiteId, Owner.TenantId, "TEST", "Test", "Address", null, null, true, 0));
            var unit = Structure.AddUnit(UnitType.ZONE, "A");
            SlotId = Structure.AddSlot(unit, "A01", VehicleType.CAR);
            UnitOfWork = new StructureEditHandlers(this, this, this);
            Service = new StructureWorkflowTestHelper(UnitOfWork);
        }

        public Task<bool> IsOwnerAsync(OwnerScope owner, CancellationToken ct)
        {
            Events.Add("authorize");
            return Task.FromResult(Authorized);
        }

        Task<OwnerScope> IOperatorSiteAuthorizer.ScopeAsync(Guid site, CancellationToken ct)
        {
            Events.Add("site-scope");
            if (!Authorized || site != SiteId) throw new StructureException("FORBIDDEN", "Not assigned.");
            return Task.FromResult(Owner);
        }

        public Task<OwnerScope> ScopeAsync(Guid site, CancellationToken ct) => Task.FromResult(Owner);

        public Task<bool> IsAuthorizedAsync(OwnerScope actor, Guid site, CancellationToken ct)
        {
            Events.Add("operator-authorize");
            return Task.FromResult(Authorized && site == SiteId);
        }

        public Task<CommitmentSnapshot> ReadSnapshotAsync(Guid tenant, Guid site, CancellationToken ct)
        {
            Events.Add("snapshot");
            return Task.FromResult(new CommitmentSnapshot([], false));
        }

        public Task<IParkingStructureEdit> BeginEditAsync(
            OwnerScope owner, Guid site, Guid? operation, CancellationToken ct)
        {
            Events.Add("begin");
            return Task.FromResult<IParkingStructureEdit>(new MemoryEdit(this));
        }

        public Task<ParkingStructure> ReadAsync(OwnerScope owner, Guid site, CommitmentSnapshot? snapshot, CancellationToken ct)
            => Task.FromResult(Structure);

        public Task<IReadOnlyList<SiteProfile>> ListAsync(OwnerScope owner, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<SiteProfile>>([Structure.Site]);

        public Task<SiteProfile> CreateAsync(OwnerScope owner, SiteProfile site, CancellationToken ct)
            => throw new NotSupportedException();

        private sealed class MemoryEdit(WorkflowFixture fixture) : IParkingStructureEdit
        {
            public ParkingStructure Structure => fixture.Structure;

            public Task CommitAsync(Guid? marked, string? reason, CancellationToken ct)
            {
                fixture.Events.Add("commit");
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                fixture.Events.Add("dispose-edit");
                return ValueTask.CompletedTask;
            }
        }
    }
}
