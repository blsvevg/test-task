namespace TaskManagement.Application.Persistence;

/// <summary>
/// Stored form of a handled create request. Holds hashes only.
/// </summary>
internal sealed class IdempotencyRecord
{
    /// <summary>Hash of the idempotency key; primary key of the table.</summary>
    public required string KeyHash { get; init; }

    /// <summary>Hash of the request content.</summary>
    public required string RequestHash { get; init; }

    /// <summary>Task created by the request. Not a foreign key, because the record outlives a deleted task.</summary>
    public required Guid TaskId { get; init; }

    /// <summary>When the request was handled.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
}
