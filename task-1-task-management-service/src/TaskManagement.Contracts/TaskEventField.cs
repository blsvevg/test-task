namespace TaskManagement.Contracts;

/// <summary>
/// Name of a changed field. An enumeration rather than text, so that no field value can end up here by mistake.
/// </summary>
public enum TaskEventField
{
    /// <summary>The title changed.</summary>
    Title,

    /// <summary>The description changed.</summary>
    Description,

    /// <summary>The status changed.</summary>
    Status,
}
