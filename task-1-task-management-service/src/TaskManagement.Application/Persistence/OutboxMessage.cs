using System.Diagnostics;
using TaskManagement.Contracts;

namespace TaskManagement.Application.Persistence;

/// <summary>
/// Event stored in the database until the broker has confirmed it.
/// </summary>
internal sealed class OutboxMessage
{
    /// <summary>Length of a W3C <c>traceparent</c> value.</summary>
    public const int TraceParentMaxLength = 55;

    /// <summary>Maximum length of <see cref="LastError"/>.</summary>
    public const int LastErrorMaxLength = 200;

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

    /// <summary>Trace of the request that caused the event, so that the trace continues after publishing.</summary>
    public string? TraceParent { get; init; }

    /// <summary>Number of failed attempts to publish.</summary>
    public int Attempts { get; private set; }

    /// <summary>Earliest time of the next attempt.</summary>
    public required DateTimeOffset NextAttemptAt { get; set; }

    /// <summary>When the broker confirmed the event, or <see langword="null"/> if it is still waiting.</summary>
    public DateTimeOffset? ProcessedAt { get; private set; }

    /// <summary>Kind of the last error. Never contains message content.</summary>
    public string? LastError { get; private set; }

    /// <summary>
    /// Creates the row for an event. Add it to the same save as the task change, so that both are stored or neither is.
    /// </summary>
    /// <param name="taskEvent">Event to publish later.</param>
    /// <returns>The row, including the trace of the current request.</returns>
    public static OutboxMessage From(TaskChangedEvent taskEvent)
    {
        ArgumentNullException.ThrowIfNull(taskEvent);
        var activity = Activity.Current;
        return new OutboxMessage
        {
            TaskId = taskEvent.TaskId,
            TaskVersion = taskEvent.Version,
            Payload = TaskEventSerializer.Serialize(taskEvent),
            OccurredAt = taskEvent.OccurredAt,
            NextAttemptAt = taskEvent.OccurredAt,
            TraceParent = activity?.IdFormat == ActivityIdFormat.W3C ? activity.Id : null,
        };
    }

    /// <summary>
    /// Records that the broker has taken over the event.
    /// </summary>
    /// <param name="now">Current time.</param>
    public void MarkPublished(DateTimeOffset now)
    {
        ProcessedAt = now;
        LastError = null;
    }

    /// <summary>
    /// Records a failed attempt and schedules the next one. Events are never given up.
    /// </summary>
    /// <param name="error">Kind of the error, without message content.</param>
    /// <param name="now">Current time.</param>
    /// <param name="maxDelay">Longest allowed delay.</param>
    public void MarkFailed(string error, DateTimeOffset now, TimeSpan maxDelay)
    {
        ArgumentNullException.ThrowIfNull(error);
        Attempts++;
        LastError = error.Length <= LastErrorMaxLength ? error : error[..LastErrorMaxLength];
        NextAttemptAt = now + ExponentialBackoff.GetDelay(Attempts, maxDelay);
    }
}
