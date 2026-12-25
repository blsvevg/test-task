namespace TaskManagement.Contracts;

/// <summary>
/// Names that the publisher and the consumers must agree on.
/// </summary>
public static class TaskEventRouting
{
    /// <summary>Durable topic exchange that receives all task events.</summary>
    public const string ExchangeName = "task-management.task-events";

    /// <summary>Binding pattern that matches every task event.</summary>
    public const string AllEventsPattern = "task.*";

    /// <summary>Path of the synchronous listener endpoint, relative to its base address.</summary>
    public const string HttpEndpointPath = "api/v1/task-events";

    /// <summary>
    /// Gets the routing key of an event, for example <c>task.created</c>.
    /// </summary>
    /// <param name="changeType">Kind of change.</param>
    /// <returns>The routing key.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind of change is unknown.</exception>
    public static string GetRoutingKey(TaskChangeType changeType) => changeType switch
    {
        TaskChangeType.Created => "task.created",
        TaskChangeType.Updated => "task.updated",
        TaskChangeType.Deleted => "task.deleted",
        _ => throw new ArgumentOutOfRangeException(nameof(changeType), changeType, "Unknown kind of change."),
    };
}
