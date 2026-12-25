using Microsoft.EntityFrameworkCore;
using Npgsql;
using TaskManagement.Application.Persistence.Configurations;

namespace TaskManagement.Application.Persistence;

/// <summary>
/// Recognises the database errors that are expected when requests compete with each other.
/// </summary>
internal static class DatabaseErrors
{
    /// <summary>
    /// Checks whether someone else changed or deleted the same task first.
    /// </summary>
    /// <param name="exception">Error reported while saving.</param>
    /// <returns><see langword="true"/> if the save lost against another change.</returns>
    public static bool IsConcurrentChange(DbUpdateException exception) =>
        // Two writers can also produce the same version, and the outbox notices it before the version check of the task.
        exception is DbUpdateConcurrencyException || ViolatesUnique(exception, OutboxMessageConfiguration.TaskVersionIndexName);

    /// <summary>
    /// Checks whether another request with the same idempotency key was saved first.
    /// </summary>
    /// <param name="exception">Error reported while saving.</param>
    /// <returns><see langword="true"/> if the key is already stored.</returns>
    public static bool IsDuplicateIdempotencyKey(DbUpdateException exception) =>
        ViolatesUnique(exception, IdempotencyRecordConfiguration.PrimaryKeyName);

    private static bool ViolatesUnique(DbUpdateException exception, string constraintName) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgresException
        && postgresException.ConstraintName == constraintName;
}
