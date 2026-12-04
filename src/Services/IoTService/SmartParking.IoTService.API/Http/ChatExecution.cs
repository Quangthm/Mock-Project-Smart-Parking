using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartParking.IoTService.Application.Assistant;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Persistence;

namespace SmartParking.IoTService.API.Http;

// Bounded active tasks are owned and awaited by the host. There is no pending generation queue.
public sealed class ChatExecution(IChatStore store, TimeProvider clock, ILogger<ChatExecution> logger) : BackgroundService, IChatExecution
{
    private readonly SemaphoreSlim slots = new(2, 2);
    private readonly ConcurrentDictionary<long, Task<RequestResult>> work = new();
    private readonly Dictionary<Guid, (DateTimeOffset Start, int Count)> windows = [];
    private readonly object gate = new();
    private readonly CancellationTokenSource stopping = new();
    private long sequence;
    public IDisposable Admit(Guid account)
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            foreach (var key in windows.Where(x => now - x.Value.Start >= TimeSpan.FromMinutes(1)).Select(x => x.Key).ToArray()) windows.Remove(key);
            windows.TryGetValue(account, out var window);
            if (window.Count >= 10 || windows.Count >= 10000 && window.Count == 0 || !slots.Wait(0)) throw new ChatFailure(429, "RATE_LIMITED");
            windows[account] = (window.Count == 0 ? now : window.Start, window.Count + 1);
            return new ChatExecutionLease(slots);
        }
    }
public async Task<RequestResult> Run(Func<CancellationToken, Task<RequestResult>> action)
    {
        stopping.Token.ThrowIfCancellationRequested();
        var id = Interlocked.Increment(ref sequence);
        var task = action(stopping.Token);
        work[id] = task;
        try { return await task; } finally { work.TryRemove(id, out _); }
    }
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var purgeAt = DateTimeOffset.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(5000);
                await store.Recover(timeout.Token);
                if (clock.GetUtcNow() >= purgeAt) { await store.Purge(timeout.Token); purgeAt = clock.GetUtcNow().AddMinutes(1); }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch { logger.LogWarning("Assistant recovery unavailable; pending requests remain recoverable in storage."); }
            try { await Task.Delay(1000, ct); } catch (OperationCanceledException) { break; }
        }
    }
    public override async Task StopAsync(CancellationToken ct)
    {
        await stopping.CancelAsync();
        await base.StopAsync(ct);
        try { await Task.WhenAll(work.Values).WaitAsync(ct); } catch (Exception) { /* DB deadlines fence late work; restart sweep does not redispatch. */ }
    }
    private int disposed;
    public override void Dispose() { if (Interlocked.Exchange(ref disposed, 1) != 0) return; stopping.Cancel(); stopping.Dispose(); base.Dispose(); }
}
