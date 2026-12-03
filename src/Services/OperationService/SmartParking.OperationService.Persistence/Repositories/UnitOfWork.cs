using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Domain;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Incidents;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class UnitOfWork(
    ReservationDbContext db,
    IReservationRepository reservations,
    IParkingSessionRepository parkingSessions,
    ISlotAllocationRepository slotAllocations, OperationsConcurrency guards, TimeProvider clock,
    Application.Reservations.IReservationProgressPublisher? progress = null,
    Application.Reservations.IReservationFactsPublisher? facts = null) : IUnitOfWork
{
    public IReservationRepository Reservations => reservations;
    public IParkingSessionRepository ParkingSessions => parkingSessions;
    public ISlotAllocationRepository SlotAllocations => slotAllocations;

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        db.Database.CurrentTransaction is not null ? new JoinedUnitOfWorkTransaction() :
            new UnitOfWorkTransaction(await db.Database.BeginTransactionAsync(cancellationToken));

    // The MassTransit EF consumer outbox owns the outer transaction when dispatching a message.
    // A joined handler must never commit/dispose that transaction ahead of inbox/outbox capture.

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var entries = db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        foreach (var entry in entries)
        {
            if (entry.Entity is OperationalIncident or OperationalIncidentHistoryEntry or ViolationFinding or SlotOverrideAudit or ConflictRecoveryRecord)
            {
                var incidentSite = (Guid)entry.Property("SiteId").CurrentValue!;
                var incidentTenant = (Guid)entry.Property("TenantId").CurrentValue!;
                if (!guards.HoldsSite(incidentSite)) throw new InvalidOperationException("Acquire the site guard before operational incident or recovery writes.");
                if (entry.State == EntityState.Modified && (!Equals(entry.Property("SiteId").OriginalValue, incidentSite) ||
                    !Equals(entry.Property("TenantId").OriginalValue, incidentTenant)))
                    throw new InvalidOperationException("Operational scope cannot change.");
                continue;
            }
            if (entry.Entity is not (ReservationRow or ParkingSessionRow or SlotAllocationRow or SiteCapacityPoolRow or StructureEditHoldRow or StructureSiteStateRow)) continue;
            var site = (Guid)entry.Property("SiteId").CurrentValue!;
            var tenant = (Guid)entry.Property("TenantId").CurrentValue!;
            if (!guards.HoldsSite(site)) throw new InvalidOperationException("Acquire the site guard before reading and changing commitments.");
            if (entry.State == EntityState.Modified && (!Equals(entry.Property("SiteId").OriginalValue, site) ||
                !Equals(entry.Property("TenantId").OriginalValue, tenant)))
                throw new InvalidOperationException("Commitment scope cannot change.");
            if (entry.Entity is StructureEditHoldRow or StructureSiteStateRow || entry.State == EntityState.Deleted) continue;
            // A verified first receipt links two unique financial IDs to an already-confirmed zero booking.
            // Any other modified property, including lifecycle, allocation or version, takes the normal guards.
            var zeroLinkOnly = entry.State == EntityState.Modified &&
                entry.Entity is ReservationRow { QuoteId: not null, DepositAmount: 0, ConfirmationEffectId: not null,
                    PaymentOrderId: not null, ZeroReceiptId: not null } &&
                entry.Property("PaymentOrderId").OriginalValue is null && entry.Property("ZeroReceiptId").OriginalValue is null &&
                entry.Properties.Where(p => p.IsModified).All(p => p.Metadata.Name is "PaymentOrderId" or "ZeroReceiptId");
            if (!zeroLinkOnly && await db.StructureEditHolds.AsNoTracking().AnyAsync(h => h.SiteId == site, cancellationToken))
            {
                // ReleaseExpiredHold changes exactly these two properties. Version advances below.
                var expiredClaim = entry.State == EntityState.Modified &&
                    entry.Entity is ReservationRow { RequestId: not null, QuoteId: not null, DepositAmount: > 0,
                        Status: "EXPIRED", ActiveClaimSlotId: null, TargetSlotId: Guid target, HoldExpiresAt: DateTimeOffset h,
                        ConfirmationState: "AWAITING_COLLECTION", ConfirmationCode: null, ConfirmedAt: null,
                        ConfirmationEffectId: null, ConfirmationEvaluatedAt: null, CollectionId: null,
                        CollectionFingerprint: null, ZeroReceiptId: null, PaymentOrderId: null } &&
                    Equals(entry.Property("Status").OriginalValue, "PENDING_PAYMENT") &&
                    Equals(entry.Property("ActiveClaimSlotId").OriginalValue, target) &&
                    Equals(entry.Property("HoldExpiresAt").OriginalValue, h) &&
                    entry.Properties.Where(p => p.IsModified).All(p => p.Metadata.Name is "Status" or "ActiveClaimSlotId") &&
                    h <= await db.Database.SqlQuery<DateTimeOffset>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(cancellationToken);
                if (!expiredClaim) throw new HoldConflictException();
            }
            var live = entry.Entity switch
            {
                ReservationRow r => r.Status is "PENDING_PAYMENT" or "CONFIRMED" or "ALLOCATED" or "PARKING",
                ParkingSessionRow s => s.ExitTime is null,
                SlotAllocationRow a => a.AllocationStatus is "RESERVED" or "OCCUPIED",
                SiteCapacityPoolRow p => p.CurrentReservedCount > 0 || p.PendingPaymentCount > 0 || p.OccupiedCount > 0 || p.ProtectedCount > 0 || p.BackupCount > 0,
                _ => false
            };
            if (live && await db.StructureSiteStates.AsNoTracking().AnyAsync(s => s.SiteId == site && (s.TenantId != tenant || !zeroLinkOnly && !s.Active), cancellationToken))
                throw new InvalidStructureEditException("Resource is inactive or belongs to another tenant.");
            if (entry.Entity is ReservationRow reservation)
            {
                if (reservation.RequestId is not null && !guards.HoldsPlate(reservation.NormalizedPlate))
                    throw new InvalidOperationException("Acquire the canonical plate guard before booking changes.");
                if (reservation.RequestId is not null && reservation.Status is ("CONFIRMED" or "ALLOCATED" or "PARKING" or "COMPLETED") &&
                    (reservation.ConfirmationEvaluatedAt is null || reservation.ConfirmedAt is null || reservation.ConfirmedAt >= reservation.ExpectedStartTime || reservation.ConfirmedAt != reservation.ConfirmationEvaluatedAt || reservation.ConfirmationEffectId is null))
                    throw new InvalidOperationException("A pre-start eligibility checkpoint is required.");
                if (entry.State == EntityState.Modified &&
                    (entry.Property(nameof(reservation.QuoteId)).IsModified ||
                     reservation.QuoteId.HasValue && entry.Properties.Any(p => p.IsModified && p.Metadata.Name is
                         nameof(reservation.AccountId) or nameof(reservation.RequestId) or nameof(reservation.TargetSlotId) or
                         nameof(reservation.ExpectedStartTime) or nameof(reservation.ExpectedEndTime) or nameof(reservation.ClaimEndTime) or
                         nameof(reservation.CreatedAt) or nameof(reservation.HoldExpiresAt) or
                         nameof(reservation.QuoteValidUntil) or nameof(reservation.TariffVersion) or nameof(reservation.CoverageVersion) or
                         nameof(reservation.IsCovered) or nameof(reservation.CoveredAmount) or nameof(reservation.SelectedPaymentMethod) or
                         nameof(reservation.BookedAmount) or nameof(reservation.DepositAmount) or nameof(reservation.Currency))))
                    throw new InvalidOperationException("Accepted quote binding is immutable.");
                if (entry.State == EntityState.Modified && entry.Property("NormalizedPlate").OriginalValue is string priorPlate && reservation.NormalizedPlate != priorPlate)
                    throw new InvalidOperationException("Accepted plate identity is immutable.");
                if (entry.State == EntityState.Modified && entry.Property("AcceptedPricingSnapshot").OriginalValue is string pricing && reservation.AcceptedPricingSnapshot != pricing)
                    throw new InvalidOperationException("Accepted pricing is immutable.");
                if (entry.State == EntityState.Modified && entry.Property("ConfirmedAt").OriginalValue is DateTimeOffset confirmed && reservation.ConfirmedAt != confirmed)
                    throw new InvalidOperationException("First confirmation history is immutable.");
                if (entry.State == EntityState.Modified && entry.Property("ConfirmationEvaluatedAt").OriginalValue is DateTimeOffset evaluated && reservation.ConfirmationEvaluatedAt != evaluated)
                    throw new InvalidOperationException("First confirmation evaluation is immutable.");
                if (entry.State == EntityState.Modified && entry.Property("ConfirmationEffectId").OriginalValue is Guid effect && reservation.ConfirmationEffectId != effect)
                    throw new InvalidOperationException("Confirmation effect identity is immutable.");
                if (entry.State == EntityState.Modified && entry.Property("AcceptedOperationalPolicySnapshot").OriginalValue is string accepted &&
                    reservation.AcceptedOperationalPolicySnapshot != accepted)
                    throw new InvalidOperationException("Accepted operational policies are immutable.");
                foreach (var name in new[] { "PaymentOrderId", "ZeroReceiptId", "CollectionId", "CollectionFingerprint" })
                    if (entry.State == EntityState.Modified && entry.Property(name).IsModified && entry.Property(name).OriginalValue != null)
                        throw new InvalidOperationException("First financial identity is immutable.");
                reservation.RecordFirstConfirmation(clock.GetUtcNow());
                if (entry.State == EntityState.Modified)
                    reservation.Version = checked((int)entry.Property("Version").OriginalValue! + 1);
            }
            if (entry.Entity is ParkingSessionRow session)
            {
                if (!guards.HoldsPlate(session.NormalizedPlate)) throw new InvalidOperationException("Acquire the plate guard before physical session writes.");
                if (entry.State == EntityState.Modified)
                {
                    if (!Equals(entry.Property("NormalizedPlate").OriginalValue, session.NormalizedPlate))
                        throw new InvalidOperationException("Physical session plate is immutable.");
                    session.Version = checked((int)entry.Property("Version").OriginalValue! + 1);
                }
            }
            if (entry.Entity is SessionFine fine && entry.State == EntityState.Modified)
                fine.Version = checked((int)entry.Property("Version").OriginalValue! + 1);
            if (entry.Entity is FinancialAppeal appeal && entry.State == EntityState.Modified)
                appeal.Version = checked((int)entry.Property("Version").OriginalValue! + 1);
        }
        foreach (var evidence in entries.Where(e => e.State == EntityState.Added).Select(e => e.Entity)
            .OfType<Domain.Reservations.ReservationCancellationEvidence>())
        {
            var booking = await db.Reservations.FindAsync([evidence.ReservationId], cancellationToken);
            if (booking is not { QuoteId: Guid quote, DepositAmount: 0 }) continue;
            if (booking.AccountId != evidence.AccountId || !guards.HoldsSite(booking.SiteId) ||
                !guards.HoldsPlate(booking.NormalizedPlate) || booking.Status is not ("CANCELLED" or "INVALIDATED"))
                throw new InvalidOperationException("Cancellation evidence requires the guarded lifecycle decision.");
            if (booking.ZeroReceiptId is Guid receipt && booking.PaymentOrderId is Guid order)
                await (facts ?? throw new InvalidOperationException("Financial outbox is unavailable."))
                    .RequestDispositionAsync(new(booking.Id, booking.AccountId, booking.TenantId, booking.SiteId,
                        quote, order, null, receipt, 0m, booking.Currency!, evidence.Reason), cancellationToken);
        }
        var changes = new HashSet<(Guid Request, Guid Account)>();
        foreach (var entry in entries)
        {
            if (entry.Entity is SmartParking.OperationService.Domain.Reservations.ReservationRequest request)
            {
                if (entry.State == EntityState.Modified) request.AdvanceProgressVersion();
                changes.Add((request.Id, request.AccountId));
            }
            else if (entry.Entity is SmartParking.OperationService.Domain.Reservations.ReservationCancellationRequest cancelRequest)
            {
                if (entry.State == EntityState.Modified) cancelRequest.AdvanceProgressVersion();
                changes.Add((cancelRequest.Id, cancelRequest.AccountId));
            }
            else if (entry.Entity is ReservationRow { RequestId: Guid id } booking)
                changes.Add((id, booking.AccountId));
        }
        if (progress is not null)
            foreach (var change in changes)
                await progress.SendAsync(new(Guid.NewGuid(), change.Request, change.Account), cancellationToken);
        return await db.SaveChangesAsync(cancellationToken);
    }

}
