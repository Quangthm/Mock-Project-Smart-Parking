using MediatR;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.Exceptions;
using SmartParking.UserService.Domain.ValueObjects;

namespace UserService.Application.Usecase.Vehicles;

public sealed class SearchOwnParkingHistoryQueryHandler(
    ICurrentActor actor,
    IAccountAuthorizationService authorization,
    IVehicleRepository vehicles,
    IOperationsParkingHistoryClient operations)
    : IRequestHandler<SearchOwnParkingHistoryQuery, DriverParkingHistoryPage>
{
    public async Task<DriverParkingHistoryPage> Handle(
        SearchOwnParkingHistoryQuery query,
        CancellationToken ct)
    {
        var request = query.Request;
        if (request.Page < 1)
            throw new AuthException("PAGE_MIN", "Page must be at least 1.", 400);
        if (request.PageSize is < 1 or > 100)
            throw new AuthException("PAGE_SIZE", "PageSize must be between 1 and 100.", 400);

        var status = string.IsNullOrWhiteSpace(request.Status) ? "ALL" : request.Status.Trim().ToUpperInvariant();
        if (status is not ("ALL" or "ACTIVE" or "COMPLETED" or "PARKING" or "PENDING_PAYMENT"))
            throw new AuthException("STATUS_INVALID", "The requested status is not supported.", 400);

        var current = await authorization.RequireDriverAsync(actor.UserId ?? throw AuthException.InvalidToken(), false, ct);
        var accountId = current.Account.Id!.Value;

        IReadOnlyList<OperationsRegistrationPeriod> periods;
        if (request.VehicleIds is null)
        {
            var available = await vehicles.ReadParkingHistoryPeriodsAsync(accountId, null, ct);
            if (available.Count > 100)
                throw new AuthException("VEHICLE_HISTORY_LIMIT", "Too many registration periods are available.", 409);
            RejectContradictoryOwnership(available);
            periods = available
                .Select(ValidatePeriod)
                .ToArray();
        }
        else
        {
            var selected = request.VehicleIds.Distinct().ToArray();
            if (selected.Length > 100)
                throw new AuthException("VEHICLE_SELECTION", "Too many vehicles were selected.", 400);
            var available = await vehicles.ReadParkingHistoryPeriodsAsync(accountId, selected, ct);
            if (available.Count != selected.Length)
                throw new AuthException("VEHICLE_SELECTION", "A selected vehicle is not available to this account.", 404);
            RejectContradictoryOwnership(available);
            periods = available
                .Select(ValidatePeriod)
                .ToArray();
        }

        var sessions = await operations.ReadAsync(
            new OperationsParkingHistoryRequest(accountId, status, periods),
            ct);

        var sorted = sessions
            .OrderByDescending(s => s.EntryTime)
            .ThenByDescending(s => s.ParkingSessionId)
            .ToArray();
        var total = sorted.Length;
        var offset = ((long)request.Page - 1) * request.PageSize;
        var pageSessions = offset >= total
            ? Array.Empty<OperationsParkingSession>()
            : sorted.Skip((int)offset).Take(request.PageSize);
        var items = pageSessions
            .Select(s => new DriverParkingHistoryItem(
                s.ParkingSessionId,
                s.ReservationId,
                s.SiteId,
                s.RecordedPlate,
                s.VehicleType,
                s.Classification,
                s.EntryTime,
                s.ExitTime,
                s.Status,
                s.ExitTime.HasValue ? s.ExitTime.Value - s.EntryTime : null))
            .ToArray();

        return new DriverParkingHistoryPage(
            items,
            request.Page,
            request.PageSize,
            total,
            offset + items.Length < total);
    }

    private static void RejectContradictoryOwnership(
        IReadOnlyList<VehicleRegistrationPeriodEvidence> periods)
    {
        if (periods.Any(period => period.HasContradictoryOwnership))
            throw new AuthException("VEHICLE_HISTORY_AMBIGUOUS",
                "Registration history cannot be safely attributed.", 409);
    }

    private static OperationsRegistrationPeriod ValidatePeriod(VehicleRegistrationPeriodEvidence period)
    {
        if (period.PeriodId == Guid.Empty ||
            period.VehicleType is not ("CAR" or "MOTORCYCLE") ||
            period.RemovedAt.HasValue && period.RemovedAt.Value <= period.RegisteredAt ||
            !LicensePlateNormalizer.TryNormalize(period.CanonicalPlate, period.VehicleType, out var canonical) ||
            canonical != period.CanonicalPlate)
            throw new AuthException("VEHICLE_DATA_INVALID",
                "A selected registration period is invalid.", 409);
        return new OperationsRegistrationPeriod(
            period.PeriodId,
            canonical,
            period.VehicleType,
            period.RegisteredAt,
            period.RemovedAt);
    }
}
