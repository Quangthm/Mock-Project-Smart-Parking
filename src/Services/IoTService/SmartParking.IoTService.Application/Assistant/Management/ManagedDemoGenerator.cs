using SmartParking.IoTService.Application.Assistant.Knowledge;
using Microsoft.Extensions.Logging;
namespace SmartParking.IoTService.Application.Assistant.Management;

// Application owns selection, budgets and current-settings checks. Adapters own HTTP/doc I/O.
public sealed class ManagedDemoGenerator(IAssistantManagementStore store, IAssistantSecretProtector secrets,
    IManagedAnswerProvider provider, TimeProvider clock, ILogger<ManagedDemoGenerator> logger, ManagedFailoverOptions? options = null,
    AssistantStageMetrics? metrics = null)
    : IDemoGroundedGenerator, IAssistantManagedRuntime
{
    private readonly ManagedFailoverOptions policy = Validate(options ?? new());
    private readonly object healthGate = new();
    private readonly Dictionary<Guid, DateTimeOffset> keyCooldowns = [];
    private readonly Dictionary<string, DateTimeOffset> modelCooldowns = new(StringComparer.Ordinal);
    // Consecutive failures per cooldown target ("key:<id>" or "model:<provider:model>") and the time of the last one.
    // A success clears them; a failure older than StreakWindow cooldowns no longer counts.
    private readonly Dictionary<string, (int Count, DateTimeOffset Last)> failureStreaks = new(StringComparer.Ordinal);
    private const int StreakWindow = 4;
    // A retry is attempted only when this much of the AI budget is left after the retry delay.
    private static readonly TimeSpan MinimumRetryBudget = TimeSpan.FromSeconds(2);
    private long healthRevision = -1;
    public bool ReleaseAuthorized => store.IsConfigured && secrets.IsConfigured;
    public Task RefreshAsync(CancellationToken ct)
    {
        lock (healthGate) { keyCooldowns.Clear(); modelCooldowns.Clear(); failureStreaks.Clear(); healthRevision = -1; }
        return Task.CompletedTask;
    }

    public Task<GroundedReply> GenerateAsync(string message, CancellationToken ct) => GenerateAsync(message, provider, ct);

    public Task<GroundedReply> GenerateAsync(string message, IManagedAnswerProvider answerProvider, CancellationToken ct) =>
        GenerateAsync(message, answerProvider, policy, ct);

    // A pipeline with another latency profile supplies its own bounds; key/model cooldowns stay shared.
    public async Task<GroundedReply> GenerateAsync(string message, IManagedAnswerProvider answerProvider,
        ManagedFailoverOptions policy, CancellationToken ct)
    {
        policy = Validate(policy);
        using var measurement = metrics?.Start("provider_failover");
        ct.ThrowIfCancellationRequested();
        if (!store.IsConfigured || !secrets.IsConfigured) throw new ManagementUnavailableException();
        using var total = CancellationTokenSource.CreateLinkedTokenSource(ct);
        total.CancelAfter(policy.TotalTimeout);
        using var ai = CancellationTokenSource.CreateLinkedTokenSource(total.Token);
        ai.CancelAfter(policy.AiTimeout); // Reserve time for final state check + local documents.
        var aiClock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var state = await store.ReadAsync(total.Token).WaitAsync(total.Token);
            if (!state.Enabled) throw new AssistantMaintenanceException(state.MaintenanceMessage);
            var candidates = ManagementRules.Candidates(state);
            if (candidates.Count == 0) throw new ManagementUnavailableException();
            SynchronizeHealth(state.Revision);
            var attempts = 0;
            // A model-wide failure in this request skips that model's other keys even before its streak cools it.
            var failedModels = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (chosen, key) in candidates)
            {
                ct.ThrowIfCancellationRequested();
                if (attempts >= policy.MaximumAttempts || ai.IsCancellationRequested) break;
                await RequireCurrent(state, total.Token);
                if (failedModels.Contains(chosen.Id + ":" + chosen.Model) ||
                    Cooling(state.Revision, chosen.Id + ":" + chosen.Model, key.CredentialVersion)) continue;
                var encrypted = await store.CredentialAsync(key.Id, key.CredentialVersion, total.Token).WaitAsync(total.Token);
                if (encrypted is null) throw new ManagementUnavailableException();
                var secret = secrets.Unprotect(key.CredentialVersion, encrypted);
                await RequireCurrent(state, total.Token); // Rotation/revocation/maintenance during decryption.
                if (ai.IsCancellationRequested) break;
                attempts++;
                var busy = false;
                for (var retried = false; ; retried = true)
                {
                    using var attempt = CancellationTokenSource.CreateLinkedTokenSource(ai.Token);
                    attempt.CancelAfter(policy.AttemptTimeout);
                    DemoGroundedUnavailableException failure;
                    try
                    {
                        var answer = await answerProvider.GenerateAsync(chosen.Id, chosen.Model, secret, message, attempt.Token).WaitAsync(attempt.Token);
                        attempt.Token.ThrowIfCancellationRequested();
                        await RequireCurrent(state, total.Token);
                        Recover(state.Revision, chosen.Id + ":" + chosen.Model, key.CredentialVersion);
                        return answer; // Valid answer (including no-answer) stops failover.
                    }
                    catch (DemoGroundedUnavailableException error) when (Recoverable(error))
                    {
                        failure = error;
                        LogFailure(chosen, failure);
                        if (failure.Failure == DemoGroundedFailure.Busy) { busy = true; break; }
                        if (failure.Failure != DemoGroundedFailure.Timeout || policy.CoolOnTimeout)
                        {
                            if (!KeyWide(failure)) failedModels.Add(chosen.Id + ":" + chosen.Model);
                            Cool(state.Revision, chosen.Id + ":" + chosen.Model, key.CredentialVersion, failure, policy);
                        }
                    }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                    {
                        failure = new DemoGroundedUnavailableException(DemoGroundedFailure.Timeout);
                        LogFailure(chosen, failure);
                        // A retry cut short by the end of the AI budget says nothing about the model's health.
                        if (policy.CoolOnTimeout && !(retried && ai.IsCancellationRequested))
                        {
                            failedModels.Add(chosen.Id + ":" + chosen.Model);
                            Cool(state.Revision, chosen.Id + ":" + chosen.Model, key.CredentialVersion, failure, policy);
                        }
                    }

                    // One retry of the same candidate for a transient failure, only while the AI budget allows it and
                    // the failure did not cool the candidate (a trial after a cooldown is a single call).
                    if (retried || policy.TransientRetryDelay is not { } delay || !Transient(failure) ||
                        policy.AiTimeout - aiClock.Elapsed < delay + MinimumRetryBudget ||
                        Cooling(state.Revision, chosen.Id + ":" + chosen.Model, key.CredentialVersion)) break;
                    try { await Task.Delay(delay, ai.Token); }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested) { break; }
                    await RequireCurrent(state, total.Token);
                    if (ai.IsCancellationRequested) break;
                }
                if (busy) break;
            }
            ct.ThrowIfCancellationRequested();
            await RequireCurrent(state, total.Token);
            return await answerProvider.KnowledgeAsync(message, total.Token).WaitAsync(total.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new DemoGroundedUnavailableException(DemoGroundedFailure.Timeout); }
    }

    private async Task RequireCurrent(ManagementState admitted, CancellationToken ct)
    {
        var current = await store.ReadAsync(ct).WaitAsync(ct);
        if (!current.Enabled) throw new AssistantMaintenanceException(current.MaintenanceMessage);
        if (current.Revision != admitted.Revision) throw new ManagementUnavailableException();
    }
    private static bool Recoverable(DemoGroundedUnavailableException failure) =>
        failure.Failure is DemoGroundedFailure.Network or DemoGroundedFailure.Timeout or DemoGroundedFailure.Busy ||
        failure.Failure == DemoGroundedFailure.ProviderRejected && failure.ProviderStatus is 401 or 403 or 408 or 429 or 500 or 502 or 503 or 504;
    private static bool KeyWide(DemoGroundedUnavailableException failure) =>
        failure.Failure == DemoGroundedFailure.ProviderRejected && failure.ProviderStatus is 401 or 403 or 429;
    private static bool Transient(DemoGroundedUnavailableException failure) =>
        failure.Failure == DemoGroundedFailure.Network ||
        failure.Failure == DemoGroundedFailure.ProviderRejected && failure.ProviderStatus is 429 or 500 or 502 or 503 or 504;
    private void LogFailure(ManagedProvider chosen, DemoGroundedUnavailableException failure) =>
        logger.LogWarning("Assistant candidate failed. Provider: {Provider}; Model: {Model}; Failure: {Failure}; ProviderStatus: {ProviderStatus}",
            chosen.Id, chosen.Model, failure.Failure, failure.ProviderStatus);
    private void SynchronizeHealth(long revision)
    {
        lock (healthGate)
        {
            if (revision <= healthRevision) return;
            keyCooldowns.Clear(); modelCooldowns.Clear(); failureStreaks.Clear(); healthRevision = revision;
        }
    }
    private void Recover(long revision, string providerId, Guid key)
    {
        lock (healthGate)
        {
            if (revision != healthRevision) return;
            failureStreaks.Remove("key:" + key);
            failureStreaks.Remove("model:" + providerId);
        }
    }
    private bool Cooling(long revision, string providerId, Guid key)
    {
        lock (healthGate)
        {
            if (revision != healthRevision) return false;
            var now = clock.GetUtcNow();
            return keyCooldowns.GetValueOrDefault(key) > now || modelCooldowns.GetValueOrDefault(providerId) > now;
        }
    }
    // The caller's policy decides the cooldown length and how many consecutive failures it takes. After a cooldown
    // expires the streak stays (within StreakWindow cooldowns), so the requests after it are trials: one more failure
    // cools again, a success clears it. Concurrent requests may each send a trial; there is no single probe slot.
    private void Cool(long revision, string providerId, Guid key, DemoGroundedUnavailableException failure,
        ManagedFailoverOptions policy)
    {
        lock (healthGate)
        {
            if (revision != healthRevision) return; // A late old-setting failure must not poison the new config.
            var keyWide = KeyWide(failure);
            var target = keyWide ? "key:" + key : "model:" + providerId;
            var now = clock.GetUtcNow();
            var count = failureStreaks.TryGetValue(target, out var previous) && now - previous.Last <= policy.Cooldown * StreakWindow
                ? previous.Count + 1 : 1;
            failureStreaks[target] = (count, now);
            if (count < policy.CooldownAfterFailures) return;
            // Never shorten a longer cooldown that is already running.
            var until = now + policy.Cooldown;
            if (keyWide) { if (keyCooldowns.GetValueOrDefault(key) < until) keyCooldowns[key] = until; }
            // Same provider/model's other keys won't cure its 503.
            else if (modelCooldowns.GetValueOrDefault(providerId) < until) modelCooldowns[providerId] = until;
        }
    }
    internal static ManagedFailoverOptions Validate(ManagedFailoverOptions value)
    {
        if (value.MaximumAttempts is < 1 or > 3 || value.TotalTimeout <= TimeSpan.Zero ||
            value.AiTimeout <= TimeSpan.Zero || value.AiTimeout >= value.TotalTimeout ||
            value.AttemptTimeout <= TimeSpan.Zero || value.Cooldown <= TimeSpan.Zero ||
            value.CooldownAfterFailures is < 1 or > 10 ||
            value.TransientRetryDelay is { } delay && (delay < TimeSpan.Zero || delay > TimeSpan.FromSeconds(5)))
            throw new ArgumentException("Invalid bounded Assistant failover policy.");
        return value;
    }
}
