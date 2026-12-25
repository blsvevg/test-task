using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace TaskManagement.IntegrationTests.Infrastructure;

/// <summary>
/// Keeps all log output of a service, including structured values and exceptions.
/// </summary>
internal sealed class LogCollector : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _entries = new();

    public IReadOnlyCollection<string> Entries => _entries;

    public ILogger CreateLogger(string categoryName) => new CollectingLogger(categoryName, _entries);

    public void Dispose()
    {
    }
}
