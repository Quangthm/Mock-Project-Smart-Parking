using MediatR;
using SmartParking.OperationService.Domain;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Application.Common.Interfaces.Persistence;
using SmartParking.OperationService.Application.Common.Interfaces.Services;
using SmartParking.OperationService.Application.Common.Models.Exceptions;
using SmartParking.OperationService.Application.DTOs;

namespace SmartParking.OperationService.Application.Usecase.ReservationGate;

public sealed record ListReservationsQuery(Guid SiteId) : IRequest<IReadOnlyList<ReservationGateEntry>>;
public sealed record ListParkingSessionsQuery(Guid SiteId) : IRequest<IReadOnlyList<ParkingSessionHistoryEntry>>;
public sealed record ScanParkingSessionCommand(Guid SiteId, Guid ReferenceId, Guid SlotId) : IRequest<ParkingSessionHistoryEntry>;
public sealed record FindReservationQuery(Guid SiteId, string Query) : IRequest<ReservationGateEntry>;
public sealed record FindWalkInSessionQuery(Guid SiteId, string Plate) : IRequest<WalkInParkingSession>;
public sealed record CheckInWalkInCommand(
    Guid SiteId, string PlateNumber, string? ImageData, string? VehicleType, Guid? PreferredSlotId = null)
    : IRequest<WalkInParkingSession>;
public sealed record CheckOutWalkInCommand(Guid SiteId, Guid SessionId, string PlateNumber, string? ImageData)
    : IRequest<WalkInParkingSession>;
public sealed record CheckInReservationCommand(Guid SiteId, Guid ReservationId, string? PlateNumber, string? ImageData)
    : IRequest<ReservationGateEntry>;
public sealed record CheckOutReservationCommand(Guid SiteId, Guid ReservationId, string? PlateNumber, string? ImageData)
    : IRequest<ReservationGateEntry>;
public sealed record CalculateCheckoutPricingQuery(
    Guid SiteId,
    Guid ReferenceId,
    string ReferenceType,
    string VehicleType,
    DateTimeOffset EntryTime,
    DateTimeOffset ExitTime) : IRequest<CheckoutPricing>;
public sealed record PrepareReservationCheckoutCommand(
    Guid SiteId,
    Guid ReservationId,
    string? PlateNumber,
    string? ImageData = null) : IRequest<CheckoutPaymentPreparation>;
public sealed record PrepareSessionCheckoutCommand(
    Guid SiteId,
    Guid SessionId,
    string? PlateNumber,
    decimal? DevelopmentTestAmount = null,
    string? ImageData = null) : IRequest<CheckoutPaymentPreparation>;

public sealed class CalculateCheckoutPricingQueryHandler(
    IOperatorIdentityClient identity,
    IParkingSessionRepository sessions,
    ICheckoutPaymentClient payment) : IRequestHandler<CalculateCheckoutPricingQuery, CheckoutPricing>
{
    public async Task<CheckoutPricing> Handle(CalculateCheckoutPricingQuery request, CancellationToken ct)
    {
        if (request.ReferenceType is not ("RESERVATION" or "PARKING_SESSION"))
            throw new ReservationGateException(400, "INVALID_REFERENCE_TYPE", "Checkout reference type is invalid.");
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        var session = request.ReferenceType == "RESERVATION"
            ? await sessions.FindByReservationAsync(scope.TenantId, request.SiteId, request.ReferenceId, true, ct)
            : await sessions.FindByIdAsync(request.ReferenceId, ct);
        if (session is null || session.TenantId != scope.TenantId || session.SiteId != request.SiteId || session.ExitTime is not null)
            throw new ReservationGateException(404, "PARKING_SESSION_NOT_FOUND", "Active parking session was not found.");
        if (session.EntryTime > request.ExitTime)
            throw new ReservationGateException(400, "INVALID_TIME_RANGE", "Checkout time range is invalid.");

        // Checkout preparation prices the actual parked visit, including reservation-originated sessions.
        return await payment.CalculateAsync(
            scope.TenantId,
            request.SiteId,
            session.Id,
            "PARKING_SESSION",
            session.VehicleType,
            session.EntryTime,
            request.ExitTime,
            ct);
    }
}

public sealed class PrepareReservationCheckoutCommandHandler(
    IOperatorIdentityClient identity,
    ICheckoutPaymentClient payment,
    ISubscribedVehicleRepository subscriptions,
    IParkingSessionRepository sessions,
    ISessionFineRepository fines,
    ISessionCheckoutPreparationRepository preparations,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    TimeProvider clock,
    IFinancialAppealRepository? appeals = null) : IRequestHandler<PrepareReservationCheckoutCommand, CheckoutPaymentPreparation>
{
    public async Task<CheckoutPaymentPreparation> Handle(
        PrepareReservationCheckoutCommand request,
        CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        var session = await sessions.FindByReservationAsync(scope.TenantId, request.SiteId, request.ReservationId, true, ct)
            ?? throw new ReservationGateException(404, "ACTIVE_SESSION_NOT_FOUND", "No active parking session was found for this reservation.");
        GateRules.VerifyPlate(session.OriginalPlate ?? session.NormalizedPlate ?? "", request.PlateNumber);
        return await GateCheckout.PrepareWithDurableCutoffAsync(
            scope.TenantId,
            request.SiteId,
            session,
            request.ReservationId,
            session.AccountId,
            null,
            request.ImageData,
            payment,
            subscriptions,
            sessions,
            fines,
            preparations,
            appeals,
            guards,
            work,
            clock,
            ct);
    }
}

public sealed class PrepareSessionCheckoutCommandHandler(
    IOperatorIdentityClient identity,
    IParkingSessionRepository sessions,
    ICheckoutPaymentClient payment,
    ISubscribedVehicleRepository subscriptions,
    ISessionFineRepository fines,
    ISessionCheckoutPreparationRepository preparations,
    IOperationsConcurrency guards,
    IUnitOfWork work,
    TimeProvider clock,
    IFinancialAppealRepository? appeals = null) : IRequestHandler<PrepareSessionCheckoutCommand, CheckoutPaymentPreparation>
{
    public async Task<CheckoutPaymentPreparation> Handle(
        PrepareSessionCheckoutCommand request,
        CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        var session = await sessions.FindForUpdateAsync(scope.TenantId, request.SiteId, request.SessionId, ct);
        if (session is null || session.ReservationId is not null || session.ExitTime is not null)
            throw new ReservationGateException(404, "PARKING_SESSION_NOT_FOUND", "Parking session was not found.");
        GateRules.VerifyPlate(session.OriginalPlate ?? session.NormalizedPlate ?? "", request.PlateNumber);
        return await GateCheckout.PrepareWithDurableCutoffAsync(
            scope.TenantId,
            request.SiteId,
            session,
            null,
            session.AccountId,
            request.DevelopmentTestAmount,
            request.ImageData,
            payment,
            subscriptions,
            sessions,
            fines,
            preparations,
            appeals,
            guards,
            work,
            clock,
            ct);
    }
}

internal static class MonthlyCoverageCheckoutPreparation
{
    public static CheckoutPaymentPreparation Create(DateTimeOffset entryTime, DateTimeOffset now) =>
        new(new CheckoutPricing(0, "VND", (decimal)Math.Max(0, (now - entryTime).TotalMinutes), true), null, true);
}

internal static class GateCheckout
{
    public static async Task<CheckoutPaymentPreparation> PrepareWithDurableCutoffAsync(
        Guid tenantId,
        Guid siteId,
        ParkingSessionRow observed,
        Guid? reservationId,
        Guid? accountId,
        decimal? developmentTestAmount,
        string? imageData,
        ICheckoutPaymentClient payment,
        ISubscribedVehicleRepository subscriptions,
        IParkingSessionRepository sessions,
        ISessionFineRepository fines,
        ISessionCheckoutPreparationRepository preparations,
        IFinancialAppealRepository? appeals,
        IOperationsConcurrency guards,
        IUnitOfWork work,
        TimeProvider clock,
        CancellationToken ct)
    {
        var cutoffAt = clock.GetUtcNow();
        var plate = observed.OriginalPlate ?? observed.NormalizedPlate ?? "";

        SessionCheckoutPreparation prep;
        decimal frozenFineTotal;
        string? penaltyReason;
        string frozenFineSnapshotJson;
        bool isCovered;

        await using (var cutoffTx = await work.BeginTransactionAsync(ct))
        {
            await guards.LockVehicleAsync(observed.NormalizedPlate!, ct);
            await guards.LockSiteAsync(siteId, ct);
            var session = await sessions.FindForUpdateAsync(tenantId, siteId, observed.Id, ct)
                ?? throw new ReservationGateException(404, "PARKING_SESSION_NOT_FOUND", "Parking session was not found.");
            if (session.ExitTime is not null)
                throw new ReservationGateException(409, "SESSION_ALREADY_COMPLETED", "Parking session has already completed.");

            isCovered = await subscriptions.IsCoveredAsync(tenantId, siteId, plate, cutoffAt, ct);
            var openFines = await fines.ListOpenBySessionAsync(session.Id, ct);

            // Apply accepted post-cutoff appeal adjustments from prior expired/unpaid orders (AC-135).
            if (appeals is not null && !session.CheckoutPaidAt.HasValue)
            {
                var priorByOrder = session.CheckoutPaymentOrderId.HasValue
                    ? await appeals.ListAcceptedPostCutoffByOrderAsync(session.CheckoutPaymentOrderId.Value, ct)
                    : Array.Empty<FinancialAppeal>();
                var priorBySession = await appeals.ListAcceptedPostCutoffBySessionAsync(session.Id, ct);
                var priorAdjustments = priorByOrder
                    .Concat(priorBySession)
                    .DistinctBy(a => a.Id)
                    .ToArray();

                foreach (var appeal in priorAdjustments)
                {
                    if (appeal.OutstandingAdjustmentAmount <= 0) continue;
                    var matchingFine = appeal.SessionFineId.HasValue
                        ? openFines.FirstOrDefault(f => f.Id == appeal.SessionFineId.Value)
                        : openFines.FirstOrDefault();
                    if (matchingFine is not null && matchingFine.IsOpenForAppealOrCheckout())
                    {
                        var reducible = Math.Min(appeal.OutstandingAdjustmentAmount, matchingFine.AdjustedAmount);
                        if (reducible > 0)
                        {
                            matchingFine.ApplyPreCutoffAdjustment(reducible, cutoffAt);
                            appeal.MarkPostCutoffAppliedPreCutoff(reducible, cutoffAt);
                        }
                    }
                }
            }

            frozenFineTotal = openFines.Sum(f => f.AdjustedAmount);
            penaltyReason = openFines.Count == 0
                ? null
                : string.Join("; ", openFines.Select(f => $"{f.FineCode}: {f.Reason}"));
            frozenFineSnapshotJson = System.Text.Json.JsonSerializer.Serialize(
                openFines.Select(f => new
                {
                    fineId = f.Id,
                    fineCode = f.FineCode,
                    reason = f.Reason,
                    originalAmount = f.OriginalAmount,
                    adjustedAmount = f.AdjustedAmount
                }));

            // Durable preparation cutoff MUST commit before Payment order creation (AC-132 / AC-133).
            prep = SessionCheckoutPreparation.Create(
                Guid.NewGuid(),
                tenantId,
                siteId,
                session.Id,
                cutoffAt,
                isCovered,
                frozenFineTotal,
                frozenFineSnapshotJson);
            await preparations.AddAsync(prep, ct);
            await work.SaveChangesAsync(ct);
            await cutoffTx.CommitAsync(ct);
        }

        if (isCovered && frozenFineTotal == 0)
            return MonthlyCoverageCheckoutPreparation.Create(observed.EntryTime, cutoffAt);

        var result = await payment.PrepareAsync(
            tenantId,
            siteId,
            observed.Id,
            reservationId,
            observed.VehicleType,
            observed.EntryTime,
            cutoffAt,
            plate,
            accountId,
            ct,
            developmentTestAmount,
            frozenFineTotal,
            penaltyReason,
            isCovered,
            frozenFineSnapshotJson);

        await BindOrderAsync(
            sessions,
            preparations,
            guards,
            work,
            observed,
            prep.Id,
            result.Order?.OrderId ?? throw new InvalidOperationException("Payment Service returned no checkout order."),
            imageData,
            clock.GetUtcNow(),
            ct,
            appeals);
        return result;
    }

    public static async Task BindOrderAsync(
        IParkingSessionRepository sessions,
        ISessionCheckoutPreparationRepository preparations,
        IOperationsConcurrency guards,
        IUnitOfWork work,
        ParkingSessionRow observed,
        Guid preparationId,
        Guid orderId,
        string? imageData,
        DateTimeOffset now,
        CancellationToken ct,
        IFinancialAppealRepository? appeals = null)
    {
        await using var transaction = await work.BeginTransactionAsync(ct);
        await guards.LockVehicleAsync(observed.NormalizedPlate!, ct);
        await guards.LockSiteAsync(observed.SiteId, ct);
        var session = await sessions.FindForUpdateAsync(observed.TenantId, observed.SiteId, observed.Id, ct)
            ?? throw new ReservationGateException(404, "PARKING_SESSION_NOT_FOUND", "Parking session was not found.");
        var bound = await preparations.GetByOrderIdAsync(orderId, ct);
        var prep = bound ?? await preparations.GetByIdAsync(preparationId, ct);
        if (prep is null || prep.TenantId != session.TenantId || prep.SiteId != session.SiteId || prep.SessionId != session.Id ||
            (prep.PaymentOrderId is { } linkedOrder && linkedOrder != orderId) ||
            (bound is not null && session.CheckoutPaymentOrderId is { } currentOrder && currentOrder != orderId))
        {
            throw new ReservationGateException(409, "CHECKOUT_ORDER_CONFLICT", "The checkout order no longer matches this parking session.");
        }

        session.CaptureCheckoutImage(imageData);
        session.AwaitCheckoutPayment(orderId);
        if (prep.PaymentOrderId is null)
            prep.BindPaymentOrder(orderId, now);
        if (appeals is not null)
        {
            var unlinkedAppeals = await appeals.ListAcceptedPostCutoffBySessionAsync(session.Id, ct);
            foreach (var appeal in unlinkedAppeals)
                appeal.LinkPaymentOrder(orderId, now);
        }
        await work.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}

public sealed class ListReservationsQueryHandler(
    IOperatorIdentityClient identity,
    IReservationRepository repository) : IRequestHandler<ListReservationsQuery, IReadOnlyList<ReservationGateEntry>>
{
    public async Task<IReadOnlyList<ReservationGateEntry>> Handle(ListReservationsQuery request, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        return await repository.ListAsync(scope.TenantId, request.SiteId, ct);
    }
}

public sealed class ListParkingSessionsQueryHandler(
    IOperatorIdentityClient identity,
    IParkingSessionRepository repository) : IRequestHandler<ListParkingSessionsQuery, IReadOnlyList<ParkingSessionHistoryEntry>>
{
    public async Task<IReadOnlyList<ParkingSessionHistoryEntry>> Handle(ListParkingSessionsQuery request, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        return await repository.ListSessionsAsync(scope.TenantId, request.SiteId, ct);
    }
}

public sealed class FindReservationQueryHandler(
    IOperatorIdentityClient identity,
    IReservationRepository repository) : IRequestHandler<FindReservationQuery, ReservationGateEntry>
{
    public async Task<ReservationGateEntry> Handle(FindReservationQuery request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Query) || request.Query.Length > 100)
            throw new ReservationGateException(400, "INVALID_QUERY", "Enter a reservation ID or plate.");

        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        return await repository.FindAsync(scope.TenantId, request.SiteId, request.Query.Trim(), ct)
            ?? throw new ReservationGateException(404, "RESERVATION_NOT_FOUND", "No matching reservation was found.");
    }
}

public sealed class FindWalkInSessionQueryHandler(
    IOperatorIdentityClient identity,
    IParkingSessionRepository repository) : IRequestHandler<FindWalkInSessionQuery, WalkInParkingSession>
{
    public async Task<WalkInParkingSession> Handle(FindWalkInSessionQuery request, CancellationToken ct)
    {
        var scope = await identity.RequireSiteAsync(request.SiteId, ct);
        return await repository.FindActiveWalkInAsync(scope.TenantId, request.SiteId, request.Plate, ct)
            ?? throw new ReservationGateException(404, "WALK_IN_SESSION_NOT_FOUND", "No active walk-in session was found for this plate.");
    }
}
