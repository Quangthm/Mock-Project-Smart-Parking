using Microsoft.EntityFrameworkCore;
using SmartParking.OperationService.Application.Passes;
using SmartParking.OperationService.Domain;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.PassPlans;

namespace SmartParking.OperationService.Persistence.Repositories;

public sealed class PassSubscriptionRequestRepository(ReservationDbContext db) : IPassSubscriptionRequestRepository
{
    public Task LockIdempotencyAsync(Guid accountId, Guid key, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"pass-subscription:{accountId:D}:{key:D}"}, 0))", ct);

    public Task LockVehicleAsync(Guid tenantId, Guid siteId, string licensePlate, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"pass-vehicle:{tenantId:D}:{siteId:D}:{licensePlate}"}, 0))", ct);

    public async Task<bool> HasCurrentOrPendingCoverageAsync(Guid tenantId, Guid siteId, string licensePlate, DateTimeOffset now, CancellationToken ct)
    {
        var active = await db.SubscribedVehicles.AsNoTracking().AnyAsync(x =>
            x.TenantId == tenantId && x.SiteId == siteId && x.LicensePlate == licensePlate &&
            x.ActiveAt <= now && now < x.ExpireAt, ct);
        if (active) return true;
        return await db.PassSubscriptionRequests.AsNoTracking().AnyAsync(x =>
            x.TenantId == tenantId && x.SiteId == siteId && x.LicensePlate == licensePlate &&
            ((x.State == "PENDING_AUTHORIZATION" && x.OverallDeadline > now) ||
             (x.State == "PENDING_ORDER" && x.OverallDeadline > now) ||
             (x.State == "PENDING_PAYMENT" && x.PaymentOrderExpiresAt > now)), ct);
    }

    public Task<PassSubscriptionRequest?> FindByKeyAsync(Guid accountId, Guid key, CancellationToken ct) =>
        db.PassSubscriptionRequests.AsNoTracking().SingleOrDefaultAsync(x => x.AccountId == accountId && x.IdempotencyKey == key, ct);

    public Task<PassSubscriptionRequest?> FindOwnAsync(Guid accountId, Guid id, CancellationToken ct) =>
        db.PassSubscriptionRequests.AsNoTracking().SingleOrDefaultAsync(x => x.AccountId == accountId && x.Id == id, ct);

    public async Task<IReadOnlyList<(PassSubscriptionRequest? Request, SubscribedVehicleRow? Entitlement)>> ReadReservationCoverageAsync(
        Guid tenantId, Guid siteId, string canonicalPlate, DateTimeOffset now, DateTimeOffset start, DateTimeOffset end,
        CancellationToken ct)
    {
        var requests = db.PassSubscriptionRequests.AsNoTracking();
        var entitlements = db.SubscribedVehicles.AsNoTracking();
        // Select candidates from either side, then correlate both sides in the same statement.
        var candidateIds = requests.Where(x => x.TenantId == tenantId && x.SiteId == siteId &&
                x.LicensePlate == canonicalPlate && x.VehicleType == "CAR" && x.State == "ACTIVE" &&
                (x.ActiveAt == null || (x.ActiveAt <= now && x.ActiveAt < end)) &&
                (x.ExpireAt == null || (now < x.ExpireAt && start < x.ExpireAt)))
            .Select(x => x.Id)
            .Union(entitlements.Where(x => x.TenantId == tenantId && x.SiteId == siteId &&
                    x.LicensePlate == canonicalPlate && x.VehicleType == "CAR" &&
                    x.ActiveAt <= now && now < x.ExpireAt && x.ActiveAt < end && start < x.ExpireAt)
                .Select(x => x.SubscriptionId));
        var rows = await (from id in candidateIds
                          join request in requests on id equals request.Id into matchingRequests
                          from request in matchingRequests.DefaultIfEmpty()
                          join entitlement in entitlements on id equals entitlement.SubscriptionId into matchingEntitlements
                          from entitlement in matchingEntitlements.DefaultIfEmpty()
                          select new { Request = request, Entitlement = entitlement })
            .Take(2).ToArrayAsync(ct);
        var candidates = new List<(PassSubscriptionRequest? Request, SubscribedVehicleRow? Entitlement)>(rows.Length);
        foreach (var row in rows)
            candidates.Add((row.Request, row.Entitlement));
        return candidates;
    }

    public async Task<IReadOnlyList<PassSubscriptionRequest>> ListOwnAsync(
        Guid accountId,
        DateTimeOffset now,
        CancellationToken ct) =>
        await db.PassSubscriptionRequests.AsNoTracking()
            .Where(x => x.AccountId == accountId &&
                (x.State == "ACTIVE" ||
                 ((x.State == "PENDING_AUTHORIZATION" || x.State == "PENDING_ORDER") && x.OverallDeadline > now) ||
                 (x.State == "PENDING_PAYMENT" && x.PaymentOrderExpiresAt > now)))
            .OrderByDescending(x => x.ActiveAt ?? x.AdmittedAt)
            .ThenByDescending(x => x.AdmittedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SubscribedVehicleRow>> ListActiveSubscribedVehiclesAsync(
        IReadOnlyCollection<string> canonicalPlates,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var plates = canonicalPlates
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (plates.Length == 0) return [];

        var activeVehicles = await db.SubscribedVehicles.AsNoTracking()
            .Where(x => x.ActiveAt <= now && now < x.ExpireAt)
            .OrderByDescending(x => x.ActiveAt)
            .ToListAsync(ct);
        return activeVehicles
            .Where(x => plates.Contains(GateRules.NormalizePlate(x.LicensePlate), StringComparer.Ordinal))
            .ToArray();
    }

    public async Task<PassSubscriptionRequest?> LockAsync(Guid id, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Pass-subscription workflow locks require a UoW transaction.");
        var row = await db.PassSubscriptionRequests.FromSqlInterpolated(
            $"SELECT * FROM pass_subscription_requests WHERE id = {id} FOR UPDATE").SingleOrDefaultAsync(ct);
        if (row is not null) await db.Entry(row).ReloadAsync(ct);
        return row;
    }

    public async Task<IReadOnlyList<Guid>> DueAsync(DateTimeOffset now, CancellationToken ct) =>
        await db.PassSubscriptionRequests.AsNoTracking()
            .Where(x => ((x.State == "PENDING_AUTHORIZATION" || x.State == "PENDING_ORDER") && x.NextActionAt <= now) ||
                        (x.State == "PENDING_PAYMENT" && x.PaymentOrderExpiresAt <= now) ||
                        (x.State == "PENDING_ORDER" && x.PaymentOrderExpiresAt == null && x.OverallDeadline <= now))
            .OrderBy(x => x.NextActionAt).ThenBy(x => x.Id).Select(x => x.Id).Take(100).ToListAsync(ct);

    public void Add(PassSubscriptionRequest request) => db.PassSubscriptionRequests.Add(request);

    public void AddSubscribedVehicle(SubscribedVehicleRecord record) => db.SubscribedVehicles.Add(new()
    {
        SubscriptionId = record.SubscriptionId,
        TenantId = record.TenantId,
        SiteId = record.SiteId,
        LicensePlate = record.LicensePlate,
        VehicleType = record.VehicleType,
        TransactionId = record.TransactionId,
        ActiveAt = record.ActiveAt,
        ExpireAt = record.ExpireAt
    });
}
