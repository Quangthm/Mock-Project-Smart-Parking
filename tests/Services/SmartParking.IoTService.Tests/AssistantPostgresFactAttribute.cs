namespace SmartParking.IoTService.Tests;

internal sealed class AssistantPostgresFactAttribute : FactAttribute
{
    public AssistantPostgresFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("SMARTPARK_TEST_ASSISTANT_NONCE") is null)
            Skip = "Run scripts/test-assistant.ps1 -Suite Postgres to provision disposable PostgreSQL.";
    }
}
