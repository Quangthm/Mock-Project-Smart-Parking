using SmartParking.IoTService.Application.Assistant.Management;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

// Latency profile of the whole-Knowledge pipeline. Legacy keeps the shared ManagedFailoverOptions.
public sealed record FaqLlmOptions
{
    private static readonly string[] ThinkingLevels = ["MINIMAL", "LOW", "MEDIUM", "HIGH"];

    public int MaximumAttempts { get; init; } = 2;
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(15);
    public TimeSpan AiTimeout { get; init; } = TimeSpan.FromSeconds(18);
    // Null uses the surface budget: 20 s Guest request, 25 s authenticated chat deadline.
    public TimeSpan? TotalTimeout { get; init; }
    // Gemini 3 thinkingLevel. MINIMAL is documented for 3.1 Flash-Lite but not for every Gemini 3 model.
    public string ThinkingLevel { get; init; } = "LOW";
    // SPARK-273 TJ: a single provider error must not block the candidate for every request of the next minute.
    // The candidate cools for Cooldown only after CooldownAfterFailures consecutive failures; a transient failure
    // (429/500/502/503/504, network) is retried once on the same candidate after RetryDelay while the AI budget allows.
    public TimeSpan Cooldown { get; init; } = TimeSpan.FromSeconds(15);
    public int CooldownAfterFailures { get; init; } = 2;
    // Null turns the retry off (configuration RetryDelayMilliseconds = -1).
    public TimeSpan? RetryDelay { get; init; } = TimeSpan.FromSeconds(1);

    public ManagedFailoverOptions Failover(int surfaceBudgetMilliseconds)
    {
        var total = TotalTimeout ?? TimeSpan.FromMilliseconds(surfaceBudgetMilliseconds);
        // A surface budget shorter than AiTimeout keeps the 18/20 reserve for the legacy fallback.
        // An explicit TotalTimeout must itself leave that reserve, so a conflicting setting fails validation.
        var ai = TotalTimeout is null && AiTimeout >= total ? total * 0.9 : AiTimeout;
        return ManagedDemoGenerator.Validate(new()
        {
            MaximumAttempts = MaximumAttempts,
            AttemptTimeout = AttemptTimeout,
            AiTimeout = ai,
            TotalTimeout = total,
            Cooldown = Cooldown,
            CooldownAfterFailures = CooldownAfterFailures,
            TransientRetryDelay = RetryDelay
        });
    }

    public FaqLlmOptions Validated(params int[] surfaceBudgetsMilliseconds)
    {
        var level = ThinkingLevel.Trim().ToUpperInvariant();
        if (!ThinkingLevels.Contains(level, StringComparer.Ordinal))
            throw new ArgumentException("Invalid Assistant FAQ LLM thinking level.");
        var normalized = this with { ThinkingLevel = level };
        foreach (var budget in surfaceBudgetsMilliseconds) normalized.Failover(budget);
        return normalized;
    }
}
