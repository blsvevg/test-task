using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace TaskManagement.IntegrationTests.Infrastructure;

/// <summary>
/// Writes the log output of one category to a shared queue.
/// </summary>
internal sealed class CollectingLogger(string category, ConcurrentQueue<string> entries) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
            ? string.Join(';', pairs.Select(pair => $"{pair.Key}={pair.Value}"))
            : string.Empty;
        entries.Enqueue($"{logLevel}|{category}|{formatter(state, exception)}|{values}|{exception}");
    }
}
