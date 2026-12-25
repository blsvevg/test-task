using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskManagement.Application.Persistence;
using TaskManagement.Infrastructure.Outbox;
using TaskManagement.Infrastructure.Persistence;

namespace TaskManagement.Infrastructure;

/// <summary>
/// Registers the infrastructure layer.
/// </summary>
public static class DependencyInjection
{
    /// <summary>Tag of health checks that decide whether the service can take requests.</summary>
    private const string ReadyTag = "ready";

    /// <summary>
    /// Adds database and outbox.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="configuration">Configuration with the connection settings.</param>
    /// <returns>The same collection.</returns>
    /// <exception cref="InvalidOperationException">The connection string is missing.</exception>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        AddPersistence(services, configuration);
        AddOutbox(services);
        return services;
    }

    private static void AddPersistence(IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(DatabaseOptionsExtensions.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{DatabaseOptionsExtensions.ConnectionStringName}' is not configured.");
        }

        services.AddDbContext<TaskManagementDbContext>(builder => builder.UseTaskDatabase(connectionString));

        // RabbitMQ is left out on purpose: while it is down, events wait in the outbox and requests still succeed.
        services.AddHealthChecks().AddDbContextCheck<TaskManagementDbContext>("database", tags: [ReadyTag]);
    }

    private static void AddOutbox(IServiceCollection services)
    {
        services.AddOptions<OutboxOptions>()
            .BindConfiguration(OutboxOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHostedService<CleanupWorker>();
    }
}
