namespace TaskManagement.Domain;

/// <summary>
/// User-editable fields of a task. Used to report what changed without revealing the values.
/// </summary>
public enum TaskItemField
{
    /// <summary>The task title.</summary>
    Title,

    /// <summary>The task description.</summary>
    Description,

    /// <summary>The task status.</summary>
    Status,
}
