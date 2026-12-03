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
