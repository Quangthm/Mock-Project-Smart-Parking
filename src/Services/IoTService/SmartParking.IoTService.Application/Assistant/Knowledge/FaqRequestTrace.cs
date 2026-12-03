using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Management;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

// SPARK-273 TH: one Information line per Guest/Chat message so a smoke run can see which path answered.
// It carries stage names, counts and published article IDs only: never the question, the reply or an account.
// Guest LatencyMs covers the whole handler; Chat LatencyMs covers generation after admission. When a stage throws
// (maintenance, settings change) the line keeps the reason known so far and the error code as outcome. An abandoned
// task may still set Kind after the line is written on cancel or timeout; that only affects a line already written.
public sealed class FaqRequestTrace(Guid requestId, string pipeline, string role)
{
    public const string None = "none", ProviderError = "provider_error", Timeout = "timeout",
        InvalidOutput = "invalid_output", UnsafeReply = "unsafe_reply", WrongScreen = "wrong_screen",
        DriverMenu = "driver_menu", UncitedUnrouted = "uncited_unrouted", NoCandidates = "no_candidates",
        PolicyMismatch = "policy_mismatch", DriverRoute = "driver_route", Language = "language",
        OtherRole = "other_role";

    private readonly long started = Stopwatch.GetTimestamp();
    private int providerCalls;

    // Model kind of the last structured reply, or "none" when no reply was parsed.
    public string Kind { get; internal set; } = None;
    // Why the delivered answer is not the model's reply; "none" when it is.
    public string FallbackReason { get; internal set; } = None;
    // The check that blocked the first reply and asked for one rewrite; "none" without a rewrite.
    public string RepairTrigger { get; internal set; } = None;
    // none | accepted | rejected | failed | skipped; for a reply rejected only for its language (SPARK-273 TJ):
    // kept (the rewrite was not deliverable, the first reply is delivered) | accepted_language (another trigger's
    // rewrite fixed it but stayed in the wrong language and is delivered).
    public string Repair { get; internal set; } = None;
    public int ProviderCalls => Volatile.Read(ref providerCalls);
    // SPARK-273 TJ: how each dispatched provider call ended, in dispatch order: an HTTP status ("503"), "ok", or an
    // error class (timeout | network | invalid | busy | configuration | error); "skipped" when the generator fell back
    // without dispatching (every candidate cooling, or no AI budget left); "none" without a provider call. Never content.
    public string ProviderStatus
    {
        get { lock (statuses) return statuses.Count == 0 ? None : string.Join(",", statuses); }
    }
    private readonly List<string> statuses = [];
    // Time the surface allows from the trace start (Guest handler or Chat generation); caps the rewrite.
    internal TimeSpan SurfaceDeadline { get; set; } = TimeSpan.MaxValue;
    internal TimeSpan Elapsed => Stopwatch.GetElapsedTime(started);
    private int callSequence;
    private string? lastProviderFailure;
    // Written only by the latest dispatched call, so a late, abandoned call cannot overwrite it.
    internal string? LastProviderFailure { get { lock (statuses) return lastProviderFailure; } }
    // Each status entry is one slot; callSequence is the number of the newest slot. Only the newest dispatched call
    // may update its slot and the last failure, under one lock, so a late abandoned call keeps its "timeout".
    // SPARK-273 TM: internal (was private) for CountingAnswerProvider, which moved to its own file.
    internal void Mark(int call, string? failure, string status)
    {
        lock (statuses)
        {
            if (callSequence != call) return;
            lastProviderFailure = failure;
            statuses[call - 1] = status;
        }
    }
    internal void CountProviderCall() => Interlocked.Increment(ref providerCalls);
    internal int Dispatch()
    {
        lock (statuses)
        {
            statuses.Add(Timeout);
            lastProviderFailure = Timeout;
            return callSequence = statuses.Count;
        }
    }
    // The generator gave up without dispatching a call for this attempt.
    internal void NoteSkipped()
    {
        lock (statuses)
        {
            statuses.Add("skipped");
            callSequence = statuses.Count;
        }
    }

    internal static string Status(DemoGroundedUnavailableException error) => error.ProviderStatus is { } status
        ? status.ToString(System.Globalization.CultureInfo.InvariantCulture)
        : error.Failure switch
        {
            DemoGroundedFailure.Timeout => Timeout,
            DemoGroundedFailure.Network => "network",
            DemoGroundedFailure.InvalidResponse or DemoGroundedFailure.ResponseTooLarge => "invalid",
            DemoGroundedFailure.Busy => "busy",
            DemoGroundedFailure.Configuration => "configuration",
            _ => "error"
        };

    internal IManagedAnswerProvider Count(IManagedAnswerProvider inner) => new CountingAnswerProvider(inner, this);

    internal static string Failure(DemoGroundedUnavailableException error) => error.Failure switch
    {
        DemoGroundedFailure.Timeout => Timeout,
        DemoGroundedFailure.InvalidResponse or DemoGroundedFailure.ResponseTooLarge => InvalidOutput,
        _ => ProviderError
    };

    public void Write(ILogger? logger, GuestReply? reply, string? error)
    {
        if (logger is null || !logger.IsEnabled(LogLevel.Information)) return;
        var sources = reply is null || reply.Sources.Length == 0
            ? None : string.Join(",", reply.Sources.Select(source => source.ArticleId));
        logger.LogInformation(
            "Assistant FAQ request. RequestId: {RequestId}; Pipeline: {Pipeline}; Role: {Role}; Mode: {Mode}; Outcome: {Outcome}; " +
            "SourceIds: {SourceIds}; Kind: {Kind}; FallbackReason: {FallbackReason}; RepairTrigger: {RepairTrigger}; Repair: {Repair}; " +
            "ProviderCalls: {ProviderCalls}; ProviderStatus: {ProviderStatus}; LatencyMs: {LatencyMs}",
            requestId, pipeline, role, reply?.Mode ?? "error", reply?.Outcome ?? error ?? "error", sources, Kind,
            FallbackReason, RepairTrigger, Repair, ProviderCalls, ProviderStatus, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }
}
