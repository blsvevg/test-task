using System.Collections.Concurrent;
using TaskManagement.Contracts;
using TaskManagement.Infrastructure.Messaging;

namespace TaskManagement.IntegrationTests.Infrastructure;

/// <summary>
/// Remembers published events and fails on request.
/// </summary>
internal sealed class RecordingPublisher : IEventPublisher
{
    private int _parallel;
    private int _maxParallel;

    public ConcurrentQueue<TaskChangedEvent> Sent { get; } = new();

    public int MaxParallel => _maxParallel;

    public TimeSpan Delay { get; set; }

    public Func<TaskChangedEvent, Exception?> FailFor { get; set; } = _ => null;

    public async Task PublishAsync(TaskChangedEvent taskEvent, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
    {
        if (FailFor(taskEvent) is { } exception)
        {
            throw exception;
        }

        var parallel = Interlocked.Increment(ref _parallel);
        InterlockedMax(ref _maxParallel, parallel);
        await Task.Delay(Delay, cancellationToken);
        Sent.Enqueue(taskEvent);
        Interlocked.Decrement(ref _parallel);
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while ((current = Volatile.Read(ref target)) < value && Interlocked.CompareExchange(ref target, value, current) != current)
        {
        }
    }
}
