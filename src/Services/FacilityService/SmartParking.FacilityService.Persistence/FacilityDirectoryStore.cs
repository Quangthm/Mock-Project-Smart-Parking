using Microsoft.Extensions.Hosting;
using Npgsql;
using Microsoft.EntityFrameworkCore;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.DTOs;
using SmartParking.FacilityService.Domain.Entities;
namespace SmartParking.FacilityService.Persistence;
public sealed class FacilityDirectoryStore(ParkingDbContext database, IUnitOfWork unitOfWork, IHostEnvironment? environment = null) : IFacilityDirectoryStore
{
    public async Task<AdminFacilityDirectoryDto> GetAdminDirectoryAsync(CancellationToken ct)
    {
        var tenants = await database.Tenants.AsNoTracking()
            .Where(tenant => tenant.DeletedAt == null)
            .OrderBy(tenant => tenant.Name).ThenBy(tenant => tenant.Code)
            .Select(tenant => new AdminTenantOptionDto(tenant.Id, tenant.Code, tenant.Name, tenant.Status))
            .ToArrayAsync(ct);
        var sites = await database.ParkingSites.AsNoTracking()
            .Where(site => site.DeletedAt == null)
            .OrderBy(site => site.Name).ThenBy(site => site.Code)
            .Select(site => new AdminSiteOptionDto(site.Id, site.TenantId, site.Code, site.Name,
                site.Status, site.Status == "ACTIVE"))
            .ToArrayAsync(ct);
        return new AdminFacilityDirectoryDto(tenants, sites);
    }

    public async Task<bool> ProvisionTenantAsync(Guid id, TenantBody body, CancellationToken ct)
    {
        if (!await database.Tenants.AnyAsync(tenant => tenant.Id == id, ct))
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
            database.Tenants.Add(new TenantEntity
            {
                Id = id,
                Code = "T-" + id.ToString("N"),
                Name = body.Name,
                Email = body.Email,
                Phone = body.Phone,
                Status = "ACTIVE"
            });
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return await database.Tenants.AnyAsync(tenant =>
            tenant.Id == id &&
            tenant.Name == body.Name &&
            tenant.Email == body.Email &&
            tenant.Phone == body.Phone &&
            tenant.Status == "ACTIVE" &&
            tenant.DeletedAt == null, ct);
    }
    public async Task<IReadOnlyList<ValidatedSite>> ValidateSitesAsync(SiteValidation body, CancellationToken ct)
    {
        if (body.AdditionalSiteOwnerId.HasValue || body.OwnerReviewedAt.HasValue)
        {
            if (environment?.IsDevelopment() != true || body.SiteIds is not [var site] ||
                body.TenantIds is not [var tenant] || body.AdditionalSiteOwnerId is not { } owner ||
                owner == Guid.Empty || body.OwnerReviewedAt is not { } reviewedAt || reviewedAt == default)
                return [];
            await database.Database.OpenConnectionAsync(ct);
            try
            {
                var lotType = await AdditionalSiteApproval.ReadLotTypeAsync((NpgsqlConnection)database.Database.GetDbConnection(),
                    null, site, tenant, owner, reviewedAt, ct);
                return lotType is null ? [] : [new ValidatedSite(site, tenant, lotType)];
            }
            finally { await database.Database.CloseConnectionAsync(); }
        }

        return await database.ParkingSites
            .AsNoTracking()
            .Where(site => body.SiteIds.Contains(site.Id) &&
                body.TenantIds.Contains(site.TenantId) &&
                site.Status == "ACTIVE" &&
                site.DeletedAt == null &&
                database.Tenants.Any(tenant => tenant.Id == site.TenantId &&
                    tenant.Status == "ACTIVE" && tenant.DeletedAt == null))
            .OrderBy(site => site.Id)
            .Select(site => new ValidatedSite(site.Id, site.TenantId))
            .ToArrayAsync(ct);
    }
}
