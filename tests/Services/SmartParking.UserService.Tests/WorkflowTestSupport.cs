using UserService.Application.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.AspNetCore.DataProtection;
using UserService.Application.Common.Interfaces.Services;
using UserService.Infrastructure.Services;
using UserService.Persistence;
using UserService.Persistence.Repositories;
namespace SmartParking.UserService.Tests;
internal sealed class TestWorkflowProtector:IWorkflowProtector
{
    private static readonly IDataProtector Protector=new EphemeralDataProtectionProvider().CreateProtector("test-workflow");
    public string Protect(string value)=>Protector.Protect(value);
    public string Unprotect(string value)=>Protector.Unprotect(value);
}
internal static class WorkflowTestSupport
{
    public static AccountWorkflowService Create(AppDbContext db,TimeProvider clock,
        IAccountAuthorizationService? authorization = null)=>new(db,new BcryptPasswordService(),new TestWorkflowProtector(),clock,
            authorization ?? TestAuthorization.Anonymous(db, clock));
}

internal static class ServiceSchema
{
    public static string Root
    {
        get
        {
            var configured = Environment.GetEnvironmentVariable("SMARTPARK_SCHEMA_ROOT");
            if (!string.IsNullOrWhiteSpace(configured)) return Path.GetFullPath(configured);
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName,"SmartParking.slnx"))) dir=dir.Parent;
            var root = dir?.FullName ?? throw new InvalidOperationException("Repository root missing.");
            if (!File.Exists(Path.Combine(root,"scripts/database/microservices/01-user-access-service-db.sql")))
                throw new InvalidOperationException("Set SMARTPARK_SCHEMA_ROOT to the arch/database-schema checkout before running database tests.");
            return root;
        }
    }
    public static async Task InitializeAsync(AppDbContext db)
    {
        await db.Database.OpenConnectionAsync();
        foreach(var path in new[] {"microservices/01-user-access-service-db.sql"})
        {
            await using var schemaCommand=new NpgsqlCommand(await File.ReadAllTextAsync(Path.Combine(Root,"scripts/database",path)),(NpgsqlConnection)db.Database.GetDbConnection());
            await schemaCommand.ExecuteNonQueryAsync();
        }
        await using var cmd = new NpgsqlCommand(await File.ReadAllTextAsync(ScriptPath("test/verify-user-access-schema.sql")),
            (NpgsqlConnection)db.Database.GetDbConnection());
        await cmd.ExecuteNonQueryAsync();
        await using var mediaCmd = new NpgsqlCommand(await File.ReadAllTextAsync(ScriptPath("test/verify-user-media-schema.sql")),
            (NpgsqlConnection)db.Database.GetDbConnection());
        await mediaCmd.ExecuteNonQueryAsync();
        await db.Database.CloseConnectionAsync();
    }
    public static string ScriptPath(string file)
    {
        var dir=new DirectoryInfo(AppContext.BaseDirectory);
        while(dir is not null && !File.Exists(Path.Combine(dir.FullName,"SmartParking.slnx")))dir=dir.Parent;
        var scriptPath = dir is null ? null : Path.Combine(dir.FullName,"scripts/database",file);
        return scriptPath is not null && File.Exists(scriptPath) ? scriptPath : Path.Combine(Root,"scripts/database",file);
    }
    public static async Task VerifyCanonicalAsync(AppDbContext db)
    {
        await db.Database.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(await File.ReadAllTextAsync(ScriptPath("test/verify-user-access-schema.sql")),
            (NpgsqlConnection)db.Database.GetDbConnection());
        await cmd.ExecuteNonQueryAsync();
        await db.Database.CloseConnectionAsync();
    }
}
internal sealed class TestParkingDirectory : IParkingDirectory
{
    public DirectorySite? AdditionalSite { get; set; }
    public List<(Guid Site, Guid Tenant, Guid Owner, DateTimeOffset ReviewedAt)> AdditionalSiteReads { get; } = [];
    public Task<DirectorySite?> ReadAdditionalSiteAsync(Guid siteId, Guid tenantId, Guid ownerId, DateTimeOffset reviewedAt, CancellationToken ct)
    {
        AdditionalSiteReads.Add((siteId, tenantId, ownerId, reviewedAt));
        return Task.FromResult(AdditionalSite);
    }

    public Func<Guid, string, string, string, CancellationToken, Task>? OnProvision { get; set; }
    public bool Unavailable { get; set; }
    public bool LoseProvisionResponse { get; set; }
    public Dictionary<Guid,Guid> Sites { get; } = [];
    public HashSet<Guid> InactiveSites { get; } = [];
    public HashSet<Guid> InactiveTenants { get; } = [];
    public HashSet<Guid> Provisioned { get; } = [];
    public Task ProvisionOwnerSiteAsync(Guid applicationId, Guid tenantId, string name, string email, string phone,
        global::UserService.Application.DTOs.OwnerLotSetupDto lot, CancellationToken ct)
    {
        if (Unavailable) throw new global::UserService.Application.Common.Models.Exceptions.AuthException("PARKING_UNAVAILABLE", "Unavailable", 503);
        lock (Provisioned) { Provisioned.Add(tenantId); Sites[applicationId] = tenantId; }
        if (LoseProvisionResponse) throw new global::UserService.Application.Common.Models.Exceptions.AuthException("PARKING_UNAVAILABLE", "Lost response", 503);
        return Task.CompletedTask;
    }
    public Task ProvisionTenantAsync(Guid id,string name,string email,string phone,CancellationToken ct)
    {
        if(Unavailable) throw new global::UserService.Application.Common.Models.Exceptions.AuthException("PARKING_UNAVAILABLE","Unavailable",503);
        lock(Provisioned) Provisioned.Add(id);
        return OnProvision?.Invoke(id,name,email,phone,ct) ?? Task.CompletedTask;
    }
    public Task<IReadOnlyList<DirectorySite>> ActiveSitesAsync(Guid[] siteIds,Guid[] tenantIds,CancellationToken ct)
    {
        if(Unavailable) throw new global::UserService.Application.Common.Models.Exceptions.AuthException("PARKING_UNAVAILABLE","Unavailable",503);
        return Task.FromResult<IReadOnlyList<DirectorySite>>(Sites.Where(s=>siteIds.Contains(s.Key)&&tenantIds.Contains(s.Value)&&!InactiveSites.Contains(s.Key)&&!InactiveTenants.Contains(s.Value)).Select(s=>new DirectorySite(s.Key,s.Value)).ToArray());
    }
}
