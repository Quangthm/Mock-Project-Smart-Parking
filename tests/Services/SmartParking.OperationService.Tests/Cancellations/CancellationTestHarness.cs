using System.Linq.Expressions;
using SmartParking.Contracts.AccountAccess;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.DTOs;
using SmartParking.OperationService.Application.Reservations;
using SmartParking.OperationService.Application.Usecase.ParkingSessions.Queries.InternalParkingHistory;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Reservations;

namespace SmartParking.OperationService.Tests.Cancellations;

internal sealed class CancellationTestHarness :
    IReservationCancellationRequestRepository,
    IReservationBookingRepository,
    IReservationAvailabilityRepository,
    IReservationPolicyRepository,
    IParkingSessionRepository,
    ISlotAllocationRepository,
    IOperationsConcurrency,
    IUnitOfWork,
    IUnitOfWorkTransaction,
    IAccountAccessRequester,
    ICancellationSagaStarter,
    ICancellationMessages
{
    public DateTimeOffset ClockNow { get; set; } = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    public List<ReservationRow> Bookings { get; } = [];
    public List<ReservationCancellationRequest> CancellationRequests { get; } = [];
    public List<ReservationCancellationEvidence> CancellationEvidences { get; } = [];
    public List<SlotAllocationRow> Allocations { get; } = [];
    public List<ParkingSessionRow> Sessions { get; } = [];
    public List<ReservationPolicyRevision> Policies { get; } = [];
    public List<AccountAccessRequestV1> AccountRequests { get; } = [];
    public FactsPublisherProxy FactsProxy { get; } = FactsPublisherProxy.Create();
    public List<Guid> StartedSagas { get; } = [];
    public List<Guid> RequestedFinalizations { get; } = [];

    public IReservationRepository Reservations => this;
    public IParkingSessionRepository ParkingSessions => this;
    public ISlotAllocationRepository SlotAllocations => this;

    public void SeedDefaultPolicy(Guid tenantId, Guid siteId)
    {
        var values = new Dictionary<string, int>
        {
            ["RESERVATION_MIN_DURATION"] = 15,
            ["RESERVATION_MAX_DURATION"] = 1440,
            ["MAX_ADVANCE_BOOKING"] = 10080,
            ["INTER_BOOKING_BUFFER"] = 0,
            ["PAYMENT_HOLD_DURATION"] = 5,
            ["RESERVATION_PROTECTION_WINDOW"] = 240,
            ["ALLOCATION_LEAD_TIME"] = 60,
            ["FACILITY_FAILURE_REFUND_LEAD_TIME"] = 15,
            ["OCCUPANCY_VALIDITY_TIMESPAN"] = 240,
            ["ARRIVAL_LATE_TOLERANCE"] = 15,
            ["RAPID_CANCELLATION_COUNT"] = 2,
            ["RAPID_CANCELLATION_WINDOW"] = 15,
            ["RAPID_CANCELLATION_RESTRICTION_DURATION"] = 180,
            ["DAILY_CANCELLATION_LIMIT"] = 5
        };

        Policies.Add(new ReservationPolicyRevision(
            Guid.NewGuid(), 1, null, null, values,
            new Dictionary<string, PolicyBound>(), null, "Asia/Ho_Chi_Minh"));
        Policies.Add(new ReservationPolicyRevision(
            Guid.NewGuid(), 1, tenantId, siteId, new Dictionary<string, int>(),
            new Dictionary<string, PolicyBound>(), true, null));
    }

    public Task LockAdmissionAsync(Guid accountId, Guid reservationId, Guid idempotencyKey, CancellationToken ct) => Task.CompletedTask;
    public Task<ReservationCancellationRequest?> FindByKeyAsync(Guid accountId, Guid reservationId, Guid idempotencyKey, CancellationToken ct) =>
        Task.FromResult(CancellationRequests.SingleOrDefault(x => x.AccountId == accountId && x.ReservationId == reservationId && x.IdempotencyKey == idempotencyKey));
    public Task<ReservationCancellationRequest?> FindOwnAsync(Guid accountId, Guid requestId, CancellationToken ct) =>
        Task.FromResult(CancellationRequests.SingleOrDefault(x => x.Id == requestId && x.AccountId == accountId));
    public Task<ReservationCancellationRequest?> FindForWorkerAsync(Guid requestId, CancellationToken ct) =>
        Task.FromResult(CancellationRequests.SingleOrDefault(x => x.Id == requestId));
    public Task<ReservationCancellationRequest?> LockAsync(Guid requestId, CancellationToken ct) =>
        Task.FromResult(CancellationRequests.SingleOrDefault(x => x.Id == requestId));
    public Task<ReservationCancellationEvidence?> FindEvidenceByReservationAsync(Guid reservationId, CancellationToken ct) =>
        Task.FromResult(CancellationEvidences.SingleOrDefault(e => e.ReservationId == reservationId));
    public void Add(ReservationCancellationRequest request) => CancellationRequests.Add(request);
    public void AddEvidence(ReservationCancellationEvidence evidence)
    {
        if (CancellationEvidences.Any(e => e.ReservationId == evidence.ReservationId))
            throw new InvalidOperationException("Duplicate cancellation evidence for reservation.");
        CancellationEvidences.Add(evidence);
    }

    public Task<BookingReadResult?> FindOwnBookingAsync(Guid accountId, Guid id, CancellationToken ct)
    {
        var r = Bookings.SingleOrDefault(x => x.AccountId == accountId && x.Id == id && x.RequestId != null);
        if (r is null) return Task.FromResult<BookingReadResult?>(null);
        var alloc = Allocations.FirstOrDefault(a => a.ReservationId == r.Id);
        var sess = Sessions.FirstOrDefault(s => s.ReservationId == r.Id && s.ExitTime == null)
                   ?? Sessions.FirstOrDefault(s => s.ReservationId == r.Id);
        var ev = CancellationEvidences.SingleOrDefault(e => e.ReservationId == r.Id);
        return Task.FromResult<BookingReadResult?>(new(r, alloc?.SlotId, alloc?.AllocationStatus, sess?.Id,
            CancellationReason: ev?.Reason,
            CancelledAt: ev?.CancelledAt,
            PhysicalSessionState: sess?.SessionStatus));
    }

    public Task<IReadOnlyList<BookingReadResult>> ListOwnBookingsAsync(Guid accountId, int take, DateTimeOffset? before, Guid? beforeId, CancellationToken ct, DateTimeOffset? from = null, DateTimeOffset? to = null) =>
        Task.FromResult<IReadOnlyList<BookingReadResult>>([]);

    public Task<ReservationRow?> FindBookingAsync(Guid reservationId, CancellationToken ct) =>
        Task.FromResult(Bookings.SingleOrDefault(r => r.Id == reservationId && r.RequestId != null));
    public Task<string?> FindZeroDispositionReasonAsync(Guid reservationId, Guid accountId, CancellationToken ct) =>
        Task.FromResult(CancellationEvidences.SingleOrDefault(e => e.ReservationId == reservationId && e.AccountId == accountId)?.Reason);
    public Task<bool> HasQuoteBindingAsync(Guid quoteId, CancellationToken ct) => Task.FromResult(Bookings.Any(r => r.QuoteId == quoteId));
    public Task<bool> OrderAssignedToAnotherReservationAsync(Guid orderId, Guid reservationId, CancellationToken ct) => Task.FromResult(false);
    public Task<DateTimeOffset> DatabaseNowAsync(CancellationToken ct) => Task.FromResult(ClockNow);
    public Task RequireDurableConfirmationAsync(CancellationToken ct) => Task.CompletedTask;
    public Task RequirePlateAvailableAsync(ReservationRow proposed, DateTimeOffset now, CancellationToken ct) => Task.CompletedTask;

    public Task<ReservationRow?> FindForUpdateAsync(Guid tenantId, Guid siteId, Guid reservationId, CancellationToken cancellationToken) =>
        Task.FromResult(Bookings.SingleOrDefault(r => r.Id == reservationId && r.TenantId == tenantId && r.SiteId == siteId));
    public Task<IReadOnlyList<ReservationGateEntry>> ListAsync(Guid tenantId, Guid siteId, CancellationToken ct) => Task.FromResult<IReadOnlyList<ReservationGateEntry>>([]);
    public Task<ReservationGateEntry?> FindAsync(Guid tenantId, Guid siteId, string query, CancellationToken ct) => Task.FromResult<ReservationGateEntry?>(null);
    public Task<ReservationGateEntry?> FindByIdAsync(Guid tenantId, Guid siteId, Guid reservationId, CancellationToken ct) => Task.FromResult<ReservationGateEntry?>(null);

    public Task AddAsync(ReservationRow entity, CancellationToken cancellationToken = default) { Bookings.Add(entity); return Task.CompletedTask; }
    public void Remove(ReservationRow entity) => Bookings.Remove(entity);

    public Task<ReservationAvailabilityFacts> ReadAsync(ReservationRow proposed, DateTimeOffset evaluatedAt, CancellationToken ct) => throw new NotImplementedException();
    public Task<ReservationAvailabilityFacts> ReadPhysicalAsync(ParkingSessionRow session, DateTimeOffset evaluatedAt, CancellationToken ct) => throw new NotImplementedException();
    public Task LockAccountAsync(Guid accountId, CancellationToken ct) => Task.CompletedTask;
    public Task<bool> HasUnclassifiedCancellationAsync(Guid accountId, CancellationToken ct) => Task.FromResult(false);
    public Task<IReadOnlyList<ReservationCancellationEvidence>> ReadCancellationsAsync(Guid accountId, DateTimeOffset dayStart, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ReservationCancellationEvidence>>(
            CancellationEvidences.Where(e => e.AccountId == accountId && (e.CancelledAt >= dayStart || e.RestrictedUntil > now)).ToArray());

    public Task<IReadOnlyList<ReservationPolicyRevision>> ReadEffectiveAsync(Guid tenantId, Guid siteId, DateTimeOffset at, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ReservationPolicyRevision>>(Policies);

    Task<ParkingSessionRow?> IParkingSessionRepository.FindByIdAsync(Guid sessionId, CancellationToken cancellationToken) =>
        Task.FromResult(Sessions.SingleOrDefault(s => s.Id == sessionId));
    public Task<IReadOnlyList<ParkingSessionRow>> ListByAccountAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ParkingSessionRow>>(Sessions.Where(s => s.AccountId == accountId)
            .OrderByDescending(s => s.EntryTime).ToArray());

    public Task<ParkingSessionRow?> FindByReservationAsync(Guid tenantId, Guid siteId, Guid reservationId, bool active, CancellationToken ct) =>
        Task.FromResult(Sessions.FirstOrDefault(s => s.TenantId == tenantId && s.SiteId == siteId && s.ReservationId == reservationId && (active ? s.ExitTime == null : s.ExitTime != null)));
    Task<ParkingSessionRow?> IParkingSessionRepository.FindForUpdateAsync(Guid tenantId, Guid siteId, Guid sessionId, CancellationToken cancellationToken) => Task.FromResult<ParkingSessionRow?>(null);
    public Task<IReadOnlyList<ParkingSessionHistoryEntry>> ListSessionsAsync(Guid tenantId, Guid siteId, CancellationToken ct) => Task.FromResult<IReadOnlyList<ParkingSessionHistoryEntry>>([]);
    public Task<WalkInParkingSession?> FindActiveWalkInAsync(Guid tenantId, Guid siteId, string plate, CancellationToken ct) => Task.FromResult<WalkInParkingSession?>(null);
    Task<IReadOnlyList<InternalParkingHistorySession>> IParkingSessionRepository.ListInternalHistoryAsync(
        Guid accountId, string? statusFilter, IReadOnlyList<InternalRegistrationPeriod> periods, CancellationToken ct) =>
        throw new NotSupportedException("Cancellation must not query parking history.");
    public Task<bool> HasActivePlateAsync(Guid tenantId, Guid siteId, string plate, CancellationToken ct) => Task.FromResult(false);
    public Task<bool> HasUncertainScanEvidenceAsync(Guid tenantId, Guid siteId, DateTimeOffset at, CancellationToken ct) =>
        throw new NotSupportedException();
    public Task<bool> HasLiveSlotAsync(Guid slotId, CancellationToken ct) =>
        throw new NotSupportedException();
    public Task AddAsync(ParkingSessionRow entity, CancellationToken cancellationToken = default) { Sessions.Add(entity); return Task.CompletedTask; }
    public void Remove(ParkingSessionRow entity) => Sessions.Remove(entity);

    public Task<IReadOnlyList<SlotAllocationRow>> FindActiveForVisitAsync(Guid tenantId, Guid siteId, Guid sessionId, Guid? reservationId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<SlotAllocationRow>>(
            Allocations.Where(a => a.TenantId == tenantId && a.SiteId == siteId &&
                (a.AllocationStatus == "RESERVED" || a.AllocationStatus == "OCCUPIED") &&
                (reservationId != null && a.ReservationId == reservationId && a.ParkingSessionId == null && a.AllocationStatus == "RESERVED")).ToList());
    public Task<IReadOnlyList<SlotAllocationRow>> FindScanAllocationsAsync(
        Guid reservationId, Guid sessionId, Guid slotId, DateTimeOffset at, CancellationToken ct) =>
        throw new NotSupportedException();
    public Task AddAsync(SlotAllocationRow entity, CancellationToken cancellationToken = default) { Allocations.Add(entity); return Task.CompletedTask; }
    public void Remove(SlotAllocationRow entity) => Allocations.Remove(entity);

    public Task LockSiteAsync(Guid siteId, CancellationToken ct) => Task.CompletedTask;
    public Task LockVehicleAsync(string identity, CancellationToken ct) => Task.CompletedTask;
    public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken) => Task.FromResult<IUnitOfWorkTransaction>(this);
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public Task RequestAsync(AccountAccessRequestV1 request, CancellationToken ct) { AccountRequests.Add(request); return Task.CompletedTask; }

    public Task StartAsync(Guid cancellationRequestId, DateTimeOffset deadline, CancellationToken ct) { StartedSagas.Add(cancellationRequestId); return Task.CompletedTask; }
    public Task RequestFinalizationAsync(Guid cancellationRequestId, CancellationToken ct) { RequestedFinalizations.Add(cancellationRequestId); return Task.CompletedTask; }
    public Task WakeAsync(Guid cancellationRequestId, DateTimeOffset deadline, CancellationToken ct) => Task.CompletedTask;
}
