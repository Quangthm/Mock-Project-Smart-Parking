using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TM: extracted from CapturedLogs (was the private nested class Logger; TM-b rename); created only by CapturedLogs.CreateLogger.
internal sealed class CapturedLogger(string category, ConcurrentQueue<(string, LogLevel, string)> entries) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
            ? string.Join(" | ", pairs.Select(pair => $"{pair.Key}={pair.Value}")) : "";
        entries.Enqueue((category, logLevel, formatter(state, exception) + " || " + values + " || " + exception));
    }
}
