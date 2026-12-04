using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace SmartParking.IoTService.Tests;

internal sealed class AssistantPrivacyLogs : ILoggerProvider, ILogger
{
    internal ConcurrentQueue<string> Lines { get; } = new();
    public ILogger CreateLogger(string categoryName) => this;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel level) => level >= LogLevel.Information;
    public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(level)) Lines.Enqueue(formatter(state, exception) + (exception?.Message ?? ""));
    }
    public void Dispose() { }
}
