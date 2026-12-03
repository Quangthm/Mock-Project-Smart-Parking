using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SmartParking.Contracts.Audit;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Incidents.Commands;
using SmartParking.OperationService.Application.Incidents.DTOs;
using SmartParking.OperationService.Application.Incidents.Queries;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Incidents;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Persistence;
using SmartParking.OperationService.Persistence.Repositories;

namespace SmartParking.OperationService.Tests.Incidents;

public sealed class IncidentAndConflictHandlerTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid SiteId = Guid.NewGuid();
    private static readonly Guid OperatorUserId = Guid.NewGuid();

    [Fact]
    public async Task ReportIncidentEnforcesIdempotencyReplayAndCrossLotDenial()
    {
        using var db = CreateDb();
        var incidents = new OperationalIncidentRepository(db);
        var lookup = new ConflictLookupRepository(db);
        var auditEvents = new List<OperationsGateAuditV1>();
        var handler = new ReportOperationalIncidentCommandHandler(
            Identity(allowed: true), incidents, lookup,
            Guards(), Work(db), Audit(auditEvents),
            TimeProvider.System, NullLogger<ReportOperationalIncidentCommandHandler>.Instance);

        var request = new ReportOperationalIncidentRequest(
            IncidentType.OutageReconciliation, null, null, null, null, null,
            DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow,
            false, null, true, null, null,
            "Gateway timeout; local incident recorded without claiming remote gate open.");

        var created = await handler.Handle(new ReportOperationalIncidentCommand(SiteId, "inc-idem-1", request), CancellationToken.None);
        Assert.False(created.IsReplayed);
        Assert.True(created.IsOfflineOutageReport);
        Assert.Single(created.History);
        Assert.Single(auditEvents);

        var replayed = await handler.Handle(new ReportOperationalIncidentCommand(SiteId, "inc-idem-1", request), CancellationToken.None);
        Assert.True(replayed.IsReplayed);
        Assert.Equal(created.Id, replayed.Id);
        Assert.Single(auditEvents);

        var mismatch = Assert.ThrowsAsync<IncidentDomainException>(() =>
            handler.Handle(new ReportOperationalIncidentCommand(
                SiteId, "inc-idem-1", request with { Description = "Different description" }), CancellationToken.None));
        Assert.Equal("IDEMPOTENCY_PAYLOAD_MISMATCH", (await mismatch).Code);

        var deniedHandler = new ReportOperationalIncidentCommandHandler(
            Identity(allowed: false), incidents, lookup,
            Guards(), Work(db), Audit(auditEvents),
            TimeProvider.System, NullLogger<ReportOperationalIncidentCommandHandler>.Instance);
        var denied = await Assert.ThrowsAsync<IncidentDomainException>(() =>
            deniedHandler.Handle(new ReportOperationalIncidentCommand(Guid.NewGuid(), null, request), CancellationToken.None));
        Assert.Equal(403, denied.StatusCode);
    }

    [Fact]
    public async Task ManualSlotOverrideRejectsOccupiedDisplacementAndPermitsUnknownRecoveryWithAudit()
    {
        using var db = CreateDb();
        var occupiedSlot = Guid.NewGuid();
        var unknownSlot = Guid.NewGuid();
        var otherSession = new ParkingSessionRow
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            SiteId = SiteId,
            CurrentSlotId = occupiedSlot,
            NormalizedPlate = "51A11111",
            VehicleType = "CAR",
            EntryTime = DateTimeOffset.UtcNow.AddHours(-1),
            SessionStatus = "ACTIVE",
            Version = 1,
            CreatedAt = DateTimeOffset.UtcNow.AddHours(-1)
        };
        db.ParkingSessions.Add(otherSession);
        await db.SaveChangesAsync();

        var slotReader = SlotReader([
            new SiteSlotSnapshot(occupiedSlot, "A-01", "CAR", "OCCUPIED", "UNRESERVED"),
            new SiteSlotSnapshot(unknownSlot, "A-02", "CAR", "UNKNOWN", "UNRESERVED")
        ]);
        var auditEvents = new List<OperationsGateAuditV1>();
        var handler = new ExecuteManualSlotOverrideCommandHandler(
            Identity(true), slotReader,
            new OperationalIncidentRepository(db),
            new SlotOverrideAuditRepository(db),
            new ConflictLookupRepository(db),
            new SlotAllocationRepository(db),
            Guards(), Work(db), Audit(auditEvents),
            TimeProvider.System, NullLogger<ExecuteManualSlotOverrideCommandHandler>.Instance);

        var displaceEx = await Assert.ThrowsAsync<IncidentDomainException>(() =>
            handler.Handle(new ExecuteManualSlotOverrideCommand(SiteId, null,
                new ExecuteManualSlotOverrideRequest(occupiedSlot, SlotOverrideCondition.AllocationConflict,
                    "Trying to reassign occupied bay", null, null, null, null)), CancellationToken.None));
        Assert.Equal(409, displaceEx.StatusCode);
        Assert.Equal("OCCUPIED_SLOT_NON_DISPLACEMENT", displaceEx.Code);

        var nonUnknownConditionEx = await Assert.ThrowsAsync<IncidentDomainException>(() =>
            handler.Handle(new ExecuteManualSlotOverrideCommand(SiteId, null,
                new ExecuteManualSlotOverrideRequest(unknownSlot, SlotOverrideCondition.AllocationConflict,
                    "Wrong condition for UNKNOWN bay", null, null, null, null)), CancellationToken.None));
        Assert.Equal("UNKNOWN_SLOT_EXCLUDED", nonUnknownConditionEx.Code);

        var recovered = await handler.Handle(new ExecuteManualSlotOverrideCommand(SiteId, "ovr-1",
            new ExecuteManualSlotOverrideRequest(unknownSlot, SlotOverrideCondition.UnknownSlotRecovery,
                "Physically verified A-02 is clear.", null, null, null, "AVAILABLE")), CancellationToken.None);

        Assert.Equal("APPLIED", recovered.OverrideStatus);
        Assert.Equal("VERIFIED_PHYSICAL:AVAILABLE", recovered.ResultingEffect);
        Assert.Single(await db.SlotOverrideAudits.ToListAsync());
        Assert.Single(auditEvents);
    }

    [Fact]
    public async Task ConflictRecoveryExcludesUnknownAndOccupiedSlotsPreservesTargetSlotAndSupportsFacilityFailureEscalation()
    {
        using var db = CreateDb();
        var now = DateTimeOffset.UtcNow;
        var originalSlot = Guid.NewGuid();
        var unknownSlot = Guid.NewGuid();
        var freeCompatibleSlot = Guid.NewGuid();
        var motoSlot = Guid.NewGuid();

        var reservation1 = CreateConfirmedReservation(originalSlot, "51A22222", now.AddHours(1), now.AddHours(3));
        var reservation2 = CreateConfirmedReservation(originalSlot, "51A33333", now.AddHours(4), now.AddHours(6));
        var occupyingSession = new ParkingSessionRow
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            SiteId = SiteId,
            CurrentSlotId = originalSlot,
            NormalizedPlate = "51A99999",
            VehicleType = "CAR",
            EntryTime = now.AddMinutes(-30),
            SessionStatus = "ACTIVE",
            Version = 1,
            CreatedAt = now.AddMinutes(-30)
        };
        var initialAllocation = new SlotAllocationRow
        {
            Id = Guid.NewGuid(),
            ReservationId = reservation1.Id,
            TenantId = TenantId,
            SiteId = SiteId,
            SlotId = originalSlot,
            AllocatedStartTime = reservation1.ExpectedStartTime,
            AllocatedEndTime = reservation1.ExpectedEndTime,
            AllocationStatus = "RESERVED",
            CreatedAt = now
        };
        db.Reservations.AddRange(reservation1, reservation2);
        db.ParkingSessions.Add(occupyingSession);
        db.SlotAllocations.Add(initialAllocation);
        await db.SaveChangesAsync();

        var slotReader = SlotReader([
            new SiteSlotSnapshot(originalSlot, "A-01", "CAR", "OCCUPIED", "RESERVED"),
            new SiteSlotSnapshot(unknownSlot, "A-02", "CAR", "UNKNOWN", "UNRESERVED"),
            new SiteSlotSnapshot(freeCompatibleSlot, "A-03", "CAR", "AVAILABLE", "UNRESERVED"),
            new SiteSlotSnapshot(motoSlot, "M-01", "MOTORCYCLE", "AVAILABLE", "UNRESERVED")
        ]);

        var listHandler = new ListReservationConflictsQueryHandler(
            Identity(true), slotReader, new ConflictLookupRepository(db));
        var conflicts = await listHandler.Handle(new ListReservationConflictsQuery(SiteId), CancellationToken.None);

        Assert.Equal(2, conflicts.Count);
        var firstConflict = conflicts.Single(c => c.ReservationId == reservation1.Id);
        Assert.Equal("SLOT_OCCUPIED_BY_OTHER_SESSION", firstConflict.ConflictReason);
        var alternative = Assert.Single(firstConflict.CompatibleAlternatives);
        Assert.Equal(freeCompatibleSlot, alternative.SlotId);

        var auditEvents = new List<OperationsGateAuditV1>();
        var recoveryHandler = new RecoverReservationConflictCommandHandler(
            Identity(true), slotReader,
            new OperationalIncidentRepository(db),
            new ConflictRecoveryRepository(db),
            new ConflictLookupRepository(db),
            new SlotAllocationRepository(db),
            Stub<IReservationAvailabilityRepository>(_ => Task.CompletedTask),
            Guards(), Work(db), Audit(auditEvents),
            TimeProvider.System, NullLogger<RecoverReservationConflictCommandHandler>.Instance);

        var unknownAttempt = await Assert.ThrowsAsync<IncidentDomainException>(() =>
            recoveryHandler.Handle(new RecoverReservationConflictCommand(SiteId, reservation1.Id, null,
                new RecoverReservationConflictRequest(ConflictRecoveryAction.AssignAlternative, unknownSlot, null, reservation1.Version, "Try unknown")),
                CancellationToken.None));
        Assert.Equal("UNKNOWN_SLOT_EXCLUDED", unknownAttempt.Code);

        var assigned = await recoveryHandler.Handle(new RecoverReservationConflictCommand(SiteId, reservation1.Id, "rec-1",
            new RecoverReservationConflictRequest(ConflictRecoveryAction.AssignAlternative, freeCompatibleSlot, null, reservation1.Version, "Moved to A-03 without displacing A-01 occupant.")),
            CancellationToken.None);

        Assert.Equal("ALLOCATED", assigned.ResultingReservationStatus);
        Assert.Equal(originalSlot, reservation1.TargetSlotId); // Original preference preserved
        Assert.Equal(freeCompatibleSlot, reservation1.ActiveClaimSlotId);
        Assert.Equal("RELEASED", initialAllocation.AllocationStatus);
        Assert.NotNull(assigned.ResultingAllocationId);

        var escalated = await recoveryHandler.Handle(new RecoverReservationConflictCommand(SiteId, reservation2.Id, "rec-2",
            new RecoverReservationConflictRequest(ConflictRecoveryAction.EscalateFacilityFailure, null, null, reservation2.Version, "No compatible alternative slot available.")),
            CancellationToken.None);

        Assert.Equal("CANCELLED", escalated.ResultingReservationStatus);
        var evidence = await db.Set<ReservationCancellationEvidence>().SingleAsync(e => e.ReservationId == reservation2.Id);
        Assert.Equal("FACILITY_FAILURE", evidence.Reason);
    }

    private static ReservationRow CreateConfirmedReservation(Guid targetSlotId, string plate, DateTimeOffset start, DateTimeOffset end)
    {
        var row = ReservationRow.PrepareQuote(
            Guid.NewGuid(),
            Guid.NewGuid(),
            plate,
            TenantId,
            SiteId,
            targetSlotId,
            "PAYOS",
            start,
            end,
            end,
            DateTimeOffset.UtcNow,
            null,
            0m,
            0m,
            0m,
            "VND",
            "{}",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow.AddMinutes(10),
            "tariff-v1",
            "coverage-v1",
            false);
        return row;
    }

    private static ReservationDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<ReservationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static IOperatorIdentityClient Identity(bool allowed) =>
        Stub<IOperatorIdentityClient>(_ =>
            allowed
                ? Task.FromResult(new OperatorSiteScope(OperatorUserId, TenantId, SiteId))
                : Task.FromException<OperatorSiteScope>(
                    new IncidentDomainException(403, "OPERATOR_LOT_UNASSIGNED", "Unassigned site.")));

    private static ISiteSlotStatusReader SlotReader(IReadOnlyList<SiteSlotSnapshot> slots) =>
        Stub<ISiteSlotStatusReader>(_ => Task.FromResult(slots));

    private static IOperationsConcurrency Guards() =>
        Stub<IOperationsConcurrency>(_ => Task.CompletedTask);

    private static IOperationsAuditPublisher Audit(List<OperationsGateAuditV1> events) =>
        Stub<IOperationsAuditPublisher>((name, args) =>
        {
            events.Add((OperationsGateAuditV1)args[0]!);
            return Task.CompletedTask;
        });

    private static IUnitOfWork Work(ReservationDbContext db)
    {
        var tx = Stub<IUnitOfWorkTransaction>(_ => Task.CompletedTask);
        return Stub<IUnitOfWork>(name => name switch
        {
            "BeginTransactionAsync" => Task.FromResult(tx),
            "SaveChangesAsync" => db.SaveChangesAsync(),
            _ => throw new NotSupportedException(name)
        });
    }

    private static T Stub<T>(Func<string, object?> call) where T : class =>
        Stub<T>((name, _) => call(name));

    private static T Stub<T>(Func<string, object?[], object?> call) where T : class
    {
        var proxy = DispatchProxy.Create<T, MethodProxy>();
        ((MethodProxy)(object)proxy).Call = call;
        return proxy;
    }

    private class MethodProxy : DispatchProxy
    {
        public Func<string, object?[], object?> Call { get; set; } = null!;

        protected override object? Invoke(MethodInfo? target, object?[]? args)
        {
            if (target?.Name == nameof(IAsyncDisposable.DisposeAsync))
                return ValueTask.CompletedTask;
            return Call(target!.Name, args ?? []);
        }
    }
}
