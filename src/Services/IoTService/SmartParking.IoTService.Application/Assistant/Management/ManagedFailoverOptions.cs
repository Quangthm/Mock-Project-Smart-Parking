namespace SmartParking.IoTService.Application.Assistant.Management;
public sealed record ManagedFailoverOptions
{
    public int MaximumAttempts { get; init; } = 3;
    public TimeSpan TotalTimeout { get; init; } = TimeSpan.FromSeconds(20);
    public TimeSpan AiTimeout { get; init; } = TimeSpan.FromSeconds(18);
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(7);
    public TimeSpan Cooldown { get; init; } = TimeSpan.FromSeconds(60);
    // False for a call whose deadline the caller cut short (SPARK-273 TH rewrite): running out of that
    // shortened time says nothing about the model's health, so it must not cool the shared model.
    public bool CoolOnTimeout { get; init; } = true;
    // SPARK-273 TJ: consecutive failures of one key/model before it cools. 1 keeps the legacy behavior.
    public int CooldownAfterFailures { get; init; } = 1;
    // SPARK-273 TJ: one retry of the same candidate after a transient failure (429/500/502/503/504, network).
    // Null keeps the legacy behavior (no retry).
    public TimeSpan? TransientRetryDelay { get; init; }
}
