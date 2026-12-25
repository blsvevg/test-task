using TaskManagement.Contracts;

namespace TaskManagement.Application.Persistence;

/// <summary>
/// Event stored in the database until the broker has confirmed it.
/// </summary>
internal sealed class OutboxMessage
{
    /// <summary>Position in the outbox, assigned by the database.</summary>
    public long Id { get; init; }

    /// <summary>Task that the event is about.</summary>
    public required Guid TaskId { get; init; }

    /// <summary>Version of the task after the change. Defines the order of events of one task.</summary>
    public required int TaskVersion { get; init; }

    /// <summary>The event as JSON.</summary>
    public required string Payload { get; init; }

    /// <summary>When the change happened.</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>
    /// Creates the row for an event. Add it to the same save as the task change, so that both are stored or neither is.
    /// </summary>
    /// <param name="taskEvent">Event to publish later.</param>
    /// <returns>The row.</returns>
    public static OutboxMessage From(TaskChangedEvent taskEvent)
    {
        ArgumentNullException.ThrowIfNull(taskEvent);
        return new OutboxMessage
        {
            TaskId = taskEvent.TaskId,
            TaskVersion = taskEvent.Version,
            Payload = TaskEventSerializer.Serialize(taskEvent),
            OccurredAt = taskEvent.OccurredAt,
        };
    }
}
