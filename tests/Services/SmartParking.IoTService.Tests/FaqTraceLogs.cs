using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TJ: captures the one-line FAQ request trace (Information) and nothing else.
internal sealed class FaqTraceLogs : ILoggerProvider, ILogger
{
    internal const string Category = "SmartParking.IoTService.Application.Assistant.Knowledge.FaqRequestTrace";
    private readonly ConcurrentQueue<string> lines = new();

    internal string[] Lines => lines.ToArray();

    public ILogger CreateLogger(string categoryName) => categoryName == Category ? this : NullLogger.Instance;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Information;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel)) lines.Enqueue(formatter(state, exception));
    }

    public void Dispose() { }
}
