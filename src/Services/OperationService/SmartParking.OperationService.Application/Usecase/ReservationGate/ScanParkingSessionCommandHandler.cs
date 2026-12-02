using MediatR;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.DTOs;
using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Usecase.ReservationGate;

public sealed class ScanParkingSessionCommandHandler(
    IOperatorIdentityClient identity,
    IParkingSessionRepository sessions,
    ISlotAllocationRepository allocations,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    IDiscoveryOwners facility,
    IDiscoveryCapacityBatchReader availability,
    DiscoveryPolicy discovery,
    IOccupancyOutboxStore outbox,
    TimeProvider clock) : IRequestHandler<ScanParkingSessionCommand, ParkingSessionHistoryEntry>
{
    public async Task<ParkingSessionHistoryEntry> Handle(ScanParkingSessionCommand request, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        var observed = await sessions.FindForUpdateAsync(scope.TenantId, request.SiteId, request.ReferenceId, ct)
            ?? await sessions.FindByReservationAsync(scope.TenantId, request.SiteId, request.ReferenceId, true, ct)
            ?? throw SessionNotFound();
        if (observed.ExitTime is not null)
            throw SessionNotFound();
        if (observed.CurrentSlotId is not null)
            return Project(observed);

        RequireUnlocatedCar(observed);

        var observedPlate = observed.NormalizedPlate!;
        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockVehicleAsync(observedPlate, ct);
        await guards.LockSiteAsync(request.SiteId, ct);
        var session = await sessions.FindForUpdateAsync(scope.TenantId, request.SiteId, observed.Id, ct)
            ?? throw SessionNotFound();
        if (session.ExitTime is not null) throw SessionNotFound();
        if (session.CurrentSlotId is not null) return Project(session);
        RequireUnlocatedCar(session);
        if (session.NormalizedPlate != observedPlate)
            throw new ReservationGateException(409, "INVALID_SESSION_STATE", "The vehicle changed during Scan.");
        var structure = await ReadStructureAsync(scope.TenantId, request.SiteId, ct);
        var result = await availability.ReadCurrentForGuardedScanAsync(structure, observedPlate, ct);
        if (result.Calculation is not { InventoryComplete: true } calculation ||
            await sessions.HasUncertainScanEvidenceAsync(scope.TenantId, request.SiteId, result.EvaluatedAt, ct))
            throw Indeterminate();

        var ordinary = calculation.Resources.Where(r => r.FixedBackup != true && r.Eligible != false).ToArray();
        var pool = ordinary.Where(r => r.FixedBackup == false && r.Eligible == true &&
            r.ActuallyOccupied == false && !r.RequiresReconciliation).ToArray();
        if (pool.Length == 0)
        {
            if (ordinary.Any(r => r.ActuallyOccupied != true && (r.RequiresReconciliation ||
                r.ActuallyOccupied is null || r.Eligible is null || r.FixedBackup is null))) throw Indeterminate();
            throw new ReservationGateException(409, "NO_AVAILABLE_SLOT", "No compatible empty bay is available.");
        }

        var slot = pool[Random.Shared.Next(pool.Length)].SlotId;
        if (await sessions.HasLiveSlotAsync(slot, ct))
            throw new ReservationGateException(409, "CAPACITY_UNAVAILABLE", "The selected bay is occupied.");
        var scannedAt = clock.GetUtcNow();
        var age = scannedAt - structure.FacilityObservedAt;
        if (discovery.MaxAge <= TimeSpan.Zero || discovery.Skew < TimeSpan.Zero ||
            age > discovery.MaxAge || age < -discovery.Skew)
            throw new ReservationGateException(503, "DEPENDENCY_UNAVAILABLE", "Facility structure is outside the discovery freshness window.");
        if (session.ReservationId is { } reservationId)
        {
            var matches = await allocations.FindScanAllocationsAsync(reservationId, session.Id, slot, scannedAt, ct);
            if (matches.Count > 1) throw Indeterminate();
            if (matches.SingleOrDefault() is { } allocation)
            {
                if (allocation.TenantId != session.TenantId || allocation.SiteId != session.SiteId ||
                    allocation.ReservationId != reservationId || allocation.AllocationStatus != "RESERVED" ||
                    allocation.ParkingSessionId is { } owner && owner != session.Id) throw Indeterminate();
                allocation.Occupy(session.Id);
            }
        }
        session.RecordSlotScan(slot, scannedAt);
        outbox.AddSnapshotRequired(request.SiteId, scannedAt);
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Project(session);
    }

    private async Task<DiscoveryCapacityScope> ReadStructureAsync(Guid tenantId, Guid siteId, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(DiscoveryPolicy.Deadline);
        try
        {
            var structure = await facility.ReadScanStructureAsync(tenantId, siteId, deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            return structure;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new DiscoveryFailure(504, "DEPENDENCY_TIMEOUT");
        }
    }

    private static void RequireUnlocatedCar(ParkingSessionRow session)
    {
        if (session.VehicleType != "CAR" || session.SessionStatus != "ACTIVE" ||
            session.CurrentSpatialUnitId.HasValue || session.LocationScannedAt.HasValue ||
            string.IsNullOrWhiteSpace(session.NormalizedPlate) ||
            Domain.GateRules.NormalizePlate(session.NormalizedPlate) != session.NormalizedPlate)
            throw new ReservationGateException(409, "INVALID_SESSION_STATE", "Scan requires an active unlocated car.");
    }

    private static ReservationGateException Indeterminate() =>
        new(503, "OCCUPANCY_RECONCILIATION_REQUIRED", "Bay occupation or eligibility could not be established.");

    private static ParkingSessionHistoryEntry Project(ParkingSessionRow session) =>
        new(session.Id, session.ReservationId, session.TenantId, session.SiteId, session.AccessItemId, session.AccountId,
            session.CurrentSlotId, null, session.OriginalPlate, session.NormalizedPlate, session.VehicleType,
            session.TicketReference, session.EntryTime, session.EntryImageUrl, session.ExitTime, session.ExitImageUrl,
            session.SessionStatus, session.Version, session.CreatedAt, session.LocationScannedAt, session.CurrentSpatialUnitId);

    private static ReservationGateException SessionNotFound() =>
        new(404, "PARKING_SESSION_NOT_FOUND", "Active parking session was not found.");
}
