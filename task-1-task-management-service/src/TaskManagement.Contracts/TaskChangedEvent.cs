namespace TaskManagement.Contracts;

/// <summary>
/// Tells other services that a task changed.
/// </summary>
/// <remarks>
/// The event deliberately contains neither title nor description, because users may enter sensitive text there.
/// Delivery through the queue is at least once: use <see cref="EventId"/> to recognise duplicates.
/// </remarks>
public sealed record TaskChangedEvent
{
    /// <summary>Unique identifier of the event. Stays the same when the event is delivered again.</summary>
    public required Guid EventId { get; init; }

    /// <summary>Identifier of the changed task.</summary>
    public required Guid TaskId { get; init; }

    /// <summary>What happened to the task.</summary>
    public required TaskChangeType ChangeType { get; init; }

    /// <summary>Status after the change, or the last status of a deleted task.</summary>
    public required TaskEventStatus Status { get; init; }

    /// <summary>Position of this change in the history of the task, starting at 1.</summary>
    public required int Version { get; init; }

    /// <summary>When the change happened, in UTC.</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>Fields that changed. Filled only for <see cref="TaskChangeType.Updated"/>.</summary>
    public IReadOnlyList<TaskEventField> ChangedFields { get; init; } = [];

    /// <summary>
    /// Checks what the type system cannot express. Use it on every event received from outside the process.
    /// </summary>
    /// <returns><see langword="true"/> if the event can be processed.</returns>
    public bool IsValid() =>
        EventId != Guid.Empty
        && TaskId != Guid.Empty
        && Version > 0
        && Enum.IsDefined(ChangeType)
        && Enum.IsDefined(Status)
        && ChangedFields is not null;
}
