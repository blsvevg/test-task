namespace TaskManagement.Application.Common;

/// <summary>
/// Expected reasons why a use case cannot be completed.
/// </summary>
public enum OperationError
{
    /// <summary>No error.</summary>
    None,

    /// <summary>The task does not exist.</summary>
    NotFound,

    /// <summary>The caller expected a different version of the task.</summary>
    VersionMismatch,

    /// <summary>Someone else changed the task at the same moment.</summary>
    ConcurrentChange,

    /// <summary>The idempotency key was already used for different content.</summary>
    IdempotencyKeyReused,

    /// <summary>The task created with this idempotency key has been deleted since.</summary>
    AlreadyDeleted,
}
