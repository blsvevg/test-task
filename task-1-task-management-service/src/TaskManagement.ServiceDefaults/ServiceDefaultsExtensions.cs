using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManagement.ServiceDefaults;

/// <summary>
/// Logging, tracing and health checks that all services share.
/// </summary>
public static class ServiceDefaultsExtensions
{
    /// <summary>Tag of health checks that decide whether a service is ready.</summary>
    public const string ReadyTag = "ready";

    /// <summary>
    /// Adds the shared setup.
    /// </summary>
    /// <param name="builder">Application builder.</param>
    /// <param name="serviceName">Name of the service in logs and traces.</param>
    /// <param name="activitySourceNames">Activity sources to trace in addition to HTTP.</param>
    /// <returns>The same builder.</returns>
    public static WebApplicationBuilder AddServiceDefaults(
        this WebApplicationBuilder builder,
        string serviceName,
        IEnumerable<string>? activitySourceNames = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        builder.Services.Configure<KestrelServerOptions>(options =>
        {
            options.AddServerHeader = false;
            // Far above the largest valid request, far below what could exhaust memory.
            options.Limits.MaxRequestBodySize = 64 * 1024;
        });
        builder.AddDefaultLogging(serviceName);
        builder.AddDefaultTracing(serviceName, activitySourceNames ?? []);
        builder.Services.AddHealthChecks();
        return builder;
    }

    /// <summary>
    /// Maps the shared endpoints.
    /// </summary>
    /// <param name="app">Application.</param>
    /// <returns>The same application.</returns>
    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapHealthEndpoints();
        return app;
    }
}
