namespace TaskManagement.Domain;

/// <summary>
/// Progress of a task.
/// </summary>
public enum TaskItemStatus
{
    /// <summary>Work has not started.</summary>
    New,

    /// <summary>Work is under way.</summary>
    InProgress,

    /// <summary>Work is finished.</summary>
    Completed,
}
