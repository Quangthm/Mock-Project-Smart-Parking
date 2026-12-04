using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace SmartParking.IoTService.Tests;

// Keeps every formatted message and structured value, so a leak in either form is caught.
// SPARK-273 TM: one shared provider instead of the nested copies in KnowledgeChatRepairTests,
// KnowledgeChatPolicyFactsTests and GuestOperatorRoleTests. Each entry still starts with the formatted message.
internal sealed class CapturedLogs : ILoggerProvider
{
    private readonly ConcurrentQueue<(string Category, LogLevel Level, string Text)> entries = new();

    internal IEnumerable<string> All => entries.Select(entry => entry.Text);

    internal string[] Lines(string category) => entries
        .Where(entry => entry.Category == category && entry.Level == LogLevel.Information)
        .Select(entry => entry.Text).ToArray();

    public ILogger CreateLogger(string categoryName) => new CapturedLogger(categoryName, entries);

    public void Dispose() { }
}
