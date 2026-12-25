using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TaskManagement.Application.Tasks;

namespace TaskManagement.Application;

/// <summary>
/// Registers the application layer.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds the use cases. The database context and the notifier must be registered separately.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ITaskService, TaskService>();
        return services;
    }
}
