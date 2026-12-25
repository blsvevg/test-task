using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Persistence;
using TaskManagement.Infrastructure.Messaging;
using TaskManagement.Infrastructure.Notifications;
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

    /// <summary>Names of the activity sources used by this layer, for the tracing setup.</summary>
    public static IReadOnlyList<string> ActivitySourceNames { get; } =
        [OutboxDispatcher.ActivitySourceName, "Npgsql", "RabbitMQ.Client.Publisher"];

    /// <summary>
    /// Adds database, outbox, broker and listener client.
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
        AddSyncListenerClient(services);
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

        services.AddOptions<RabbitMqOptions>()
            .BindConfiguration(RabbitMqOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<IOutboxDispatcher, OutboxDispatcher>();
        services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();
        services.AddHostedService<OutboxDispatcherWorker>();
        services.AddHostedService<CleanupWorker>();
    }

    private static void AddSyncListenerClient(IServiceCollection services)
    {
        services.AddOptions<SyncListenerOptions>()
            .BindConfiguration(SyncListenerOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services
            .AddHttpClient<ITaskChangeNotifier, HttpTaskChangeNotifier>((provider, client) =>
                client.BaseAddress = provider.GetRequiredService<IOptions<SyncListenerOptions>>().Value.BaseUrl)
            .AddStandardResilienceHandler()
            .Configure((resilience, provider) =>
            {
                var settings = provider.GetRequiredService<IOptions<SyncListenerOptions>>().Value;
                resilience.TotalRequestTimeout.Timeout = settings.TotalTimeout;
                resilience.AttemptTimeout.Timeout = settings.AttemptTimeout;

                // Repeating this POST is safe: the event keeps its identifier and the listener only logs it.
                resilience.Retry.MaxRetryAttempts = 1;
                resilience.Retry.Delay = TimeSpan.FromMilliseconds(100);

                // While the listener is down, skip the call instead of slowing down every user request.
                resilience.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
                resilience.CircuitBreaker.MinimumThroughput = 6;
                resilience.CircuitBreaker.FailureRatio = 0.5;
                resilience.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(10);
            });
    }
}
