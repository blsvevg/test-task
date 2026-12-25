using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Infrastructure.Persistence;

/// <summary>
/// Database settings shared by the running service and the migration tools.
/// </summary>
internal static class DatabaseOptionsExtensions
{
    /// <summary>Name of the connection string.</summary>
    public const string ConnectionStringName = "TaskDatabase";

    /// <summary>
    /// Selects PostgreSQL, retries on transient errors and snake_case names.
    /// </summary>
    /// <param name="builder">Options to configure.</param>
    /// <param name="connectionString">Connection string.</param>
    /// <returns>The same options.</returns>
    public static DbContextOptionsBuilder UseTaskDatabase(this DbContextOptionsBuilder builder, string? connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql
                // The migrations are in this project, not next to the database context.
                .MigrationsAssembly(typeof(DatabaseOptionsExtensions).Assembly.GetName().Name)
                .EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(2),
                    errorCodesToAdd: null))
            .UseSnakeCaseNamingConvention()
            // Conflicting writes are expected and handled. Unexpected failures are still logged as errors by whoever
            // receives the exception, so these two events would only cause false alarms.
            .ConfigureWarnings(warnings => warnings.Log(
                (RelationalEventId.CommandError, LogLevel.Debug),
                (CoreEventId.SaveChangesFailed, LogLevel.Debug)));
}
