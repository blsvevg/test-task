using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TaskManagement.Application.Persistence;

namespace TaskManagement.Infrastructure.Persistence;

/// <summary>
/// Creates the database context for <c>dotnet ef</c> and the migration bundle, without starting the API.
/// </summary>
/// <remarks>
/// The connection string comes from the environment variable <c>ConnectionStrings__TaskDatabase</c>, so that no
/// password appears on a command line. Creating a migration does not need a connection.
/// </remarks>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TaskManagementDbContext>
{
    /// <inheritdoc />
    public TaskManagementDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(
            $"ConnectionStrings__{DatabaseOptionsExtensions.ConnectionStringName}");

        var builder = new DbContextOptionsBuilder<TaskManagementDbContext>();
        builder.UseTaskDatabase(connectionString);
        return new TaskManagementDbContext(builder.Options);
    }
}
