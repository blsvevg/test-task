namespace TaskManagement.Contracts;

/// <summary>
/// Task status as published to other services. Kept separate from the domain so that both can evolve independently.
/// </summary>
public enum TaskEventStatus
{
    /// <summary>Work has not started.</summary>
    New,

    /// <summary>Work is under way.</summary>
    InProgress,

    /// <summary>Work is finished.</summary>
    Completed,
}
