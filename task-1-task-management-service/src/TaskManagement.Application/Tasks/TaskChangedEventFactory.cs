using TaskManagement.Contracts;
using TaskManagement.Domain;

namespace TaskManagement.Application.Tasks;

/// <summary>
/// Creates events from tasks. The only place where domain data enters an event.
/// </summary>
internal static class TaskChangedEventFactory
{
    /// <summary>
    /// Describes the creation of a task.
    /// </summary>
    /// <param name="task">New task.</param>
    /// <returns>The event.</returns>
    public static TaskChangedEvent Created(TaskItem task) =>
        Create(task, TaskChangeType.Created, task.Version, task.CreatedAt, []);

    /// <summary>
    /// Describes a change of a task.
    /// </summary>
    /// <param name="task">Task after the change.</param>
    /// <param name="changedFields">Fields that changed.</param>
    /// <returns>The event.</returns>
    public static TaskChangedEvent Updated(TaskItem task, IReadOnlyList<TaskItemField> changedFields) =>
        Create(task, TaskChangeType.Updated, task.Version, task.UpdatedAt, [.. changedFields.Select(ToContract)]);

    /// <summary>
    /// Describes the deletion of a task. It takes the next version, so that it sorts after all earlier events.
    /// </summary>
    /// <param name="task">Task before the deletion.</param>
    /// <param name="deletedAt">Time of the deletion.</param>
    /// <returns>The event.</returns>
    public static TaskChangedEvent Deleted(TaskItem task, DateTimeOffset deletedAt) =>
        Create(task, TaskChangeType.Deleted, task.Version + 1, deletedAt, []);

    private static TaskChangedEvent Create(
        TaskItem task,
        TaskChangeType changeType,
        int version,
        DateTimeOffset occurredAt,
        IReadOnlyList<TaskEventField> changedFields) => new()
        {
            EventId = Guid.NewGuid(),
            TaskId = task.Id,
            ChangeType = changeType,
            Status = ToContract(task.Status),
            Version = version,
            OccurredAt = occurredAt,
            ChangedFields = changedFields,
        };

    private static TaskEventStatus ToContract(TaskItemStatus status) => status switch
    {
        TaskItemStatus.New => TaskEventStatus.New,
        TaskItemStatus.InProgress => TaskEventStatus.InProgress,
        TaskItemStatus.Completed => TaskEventStatus.Completed,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown status."),
    };

    private static TaskEventField ToContract(TaskItemField field) => field switch
    {
        TaskItemField.Title => TaskEventField.Title,
        TaskItemField.Description => TaskEventField.Description,
        TaskItemField.Status => TaskEventField.Status,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
    };
}
