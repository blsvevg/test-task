namespace TaskManagement.Contracts;

/// <summary>
/// What happened to a task.
/// </summary>
public enum TaskChangeType
{
    /// <summary>The task was created.</summary>
    Created,

    /// <summary>At least one field of the task changed.</summary>
    Updated,

    /// <summary>The task was permanently deleted.</summary>
    Deleted,
}
