using Npgsql;

namespace SmartParking.FacilityService.Tests;

// Each case gets an isolated database initialized from the shipped Facility schema.
internal sealed class FacilityDiscoveryFixture : IAsyncDisposable
{
    private static readonly string[] DdlFiles =
    [
        "scripts/database/microservices/02-facility-service-db.sql",
        "scripts/database/microservices/03a-parking-structure-ops-service-db.sql"
    ];

    private readonly string adminConnection;
    private readonly string databaseName;

    public NpgsqlDataSource DataSource { get; }
    public Guid TenantId { get; } = Guid.NewGuid();
    public Guid SiteId { get; } = Guid.NewGuid();
    public Guid UnitId { get; } = Guid.NewGuid();
    public Guid SlotId { get; } = Guid.NewGuid();

    private FacilityDiscoveryFixture(string admin, string database)
    {
        adminConnection = admin;
        databaseName = database;
        var settings = new NpgsqlConnectionStringBuilder(admin) { Database = database };
        DataSource = NpgsqlDataSource.Create(settings.ConnectionString);
    }

    public static async Task<FacilityDiscoveryFixture> CreateAsync(params string[] additionalDdl)
    {
        var admin = Environment.GetEnvironmentVariable("SMARTPARK_STRUCTURE_TEST_CONNECTION")
            ?? throw new InvalidOperationException(
                "SMARTPARK_STRUCTURE_TEST_CONNECTION must point at an isolated PostgreSQL server with CREATE DATABASE permission.");
        // Only a fixed prefix and our own random GUID are interpolated, never user input.
        var database = "facility_discovery_test_" + Guid.NewGuid().ToString("N");
        await using (var connection = new NpgsqlConnection(admin))
        {
            await connection.OpenAsync();
            await new NpgsqlCommand($"CREATE DATABASE {database}", connection).ExecuteNonQueryAsync();
        }

        var fixture = new FacilityDiscoveryFixture(admin, database);
        try
        {
            var root = FindRepositoryRoot();
            foreach (var file in DdlFiles.Concat(additionalDdl))
                await fixture.ExecuteAsync(await File.ReadAllTextAsync(Path.Combine(root, file)));
            await fixture.SeedAsync();
            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync();
            throw;
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SmartParking.slnx"))) return directory.FullName;
            directory = directory.Parent;
        }
        throw new InvalidOperationException("Repository root is not available.");
    }

    // Seeds the minimum facility aggregate the store projects onto. Every FK and NOT NULL
    // declared by 02-facility-service-db.sql / parking-tenants.sql is satisfied.
    private async Task SeedAsync() => await ExecuteAsync($"""
        INSERT INTO tenants(id, code, name, contact_email, contact_phone)
        VALUES ('{TenantId}', 'OCC', 'Occupancy Test', 'occupancy@example.com', '0000000000');

        INSERT INTO parking_sites(id, tenant_id, site_code, name, address)
        VALUES ('{SiteId}', '{TenantId}', 'OCC', 'Occupancy Test', 'Test Address');

        INSERT INTO spatial_units(id, tenant_id, site_id, path, unit_type, name)
        VALUES ('{UnitId}', '{TenantId}', '{SiteId}', 'A', 'ZONE', 'A');

        INSERT INTO parking_slots(id, tenant_id, site_id, spatial_unit_id, slot_code, physical_state)
        VALUES ('{SlotId}', '{TenantId}', '{SiteId}', '{UnitId}', 'A01', 'AVAILABLE');
        """);

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = await DataSource.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public async ValueTask DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await using var connection = new NpgsqlConnection(adminConnection);
        await connection.OpenAsync();
        // Only the generated-name database created by this fixture.
        await new NpgsqlCommand($"DROP DATABASE IF EXISTS {databaseName} WITH (FORCE)", connection)
            .ExecuteNonQueryAsync();
    }
}
