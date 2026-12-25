using System.Collections.Concurrent;
using TaskManagement.Contracts;
using TaskManagement.QueueListener;

namespace TaskManagement.IntegrationTests.Infrastructure;

/// <summary>
/// Remembers received events and fails on request.
/// </summary>
internal sealed class RecordingHandler : ITaskEventHandler
{
    private int _attempts;

    public ConcurrentQueue<TaskChangedEvent> Received { get; } = new();

    public int Attempts => _attempts;

    public Func<TaskChangedEvent, bool> FailFor { get; init; } = _ => false;

    public Task HandleAsync(TaskChangedEvent taskEvent, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _attempts);
        if (FailFor(taskEvent))
        {
            throw new InvalidOperationException("Simulated failure.");
        }

        Received.Enqueue(taskEvent);
        return Task.CompletedTask;
    }
}
