using TaskManagement.Contracts;

namespace TaskManagement.QueueListener;

/// <summary>
/// Logs received events.
/// </summary>
/// <param name="logger">Logger.</param>
internal sealed partial class LoggingTaskEventHandler(ILogger<LoggingTaskEventHandler> logger) : ITaskEventHandler
{
    /// <inheritdoc />
    public Task HandleAsync(TaskChangedEvent taskEvent, CancellationToken cancellationToken)
    {
        LogEventReceived(
            logger,
            taskEvent.ChangeType,
            taskEvent.TaskId,
            taskEvent.Version,
            taskEvent.Status,
            string.Join(',', taskEvent.ChangedFields),
            taskEvent.OccurredAt,
            taskEvent.EventId);
        return Task.CompletedTask;
    }

    [LoggerMessage(EventId = 5000, Level = LogLevel.Information, Message = "Received from queue: task {TaskId} {ChangeType}, version {TaskVersion}, status {TaskStatus}, changed fields [{ChangedFields}], occurred at {OccurredAt:O}, event {TaskEventId}")]
    private static partial void LogEventReceived(
        ILogger logger,
        TaskChangeType changeType,
        Guid taskId,
        int taskVersion,
        TaskEventStatus taskStatus,
        string changedFields,
        DateTimeOffset occurredAt,
        Guid taskEventId);
}
