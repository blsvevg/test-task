using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace TaskManagement.ServiceDefaults;

/// <summary>
/// Sets up OpenTelemetry tracing.
/// </summary>
internal static class TracingExtensions
{
    /// <summary>Standard OpenTelemetry setting with the address of the collector.</summary>
    private const string EndpointSetting = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>
    /// Traces incoming and outgoing HTTP calls and the given sources. Exports only if an endpoint is configured.
    /// </summary>
    /// <param name="builder">Application builder.</param>
    /// <param name="serviceName">Name shown in the tracing tool.</param>
    /// <param name="activitySourceNames">Additional sources.</param>
    public static void AddDefaultTracing(this IHostApplicationBuilder builder, string serviceName, IEnumerable<string> activitySourceNames)
    {
        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName, serviceInstanceId: Environment.MachineName))
            .WithTracing(tracing => tracing
                .SetSampler(new ParentBasedSampler(new IdleDatabaseSpanSampler()))
                .AddAspNetCoreInstrumentation(options => options.Filter =
                    context => !context.Request.Path.StartsWithSegments(HealthEndpoints.BasePath))
                .AddHttpClientInstrumentation()
                .AddSource([.. activitySourceNames]));

        if (!string.IsNullOrWhiteSpace(builder.Configuration[EndpointSetting]))
        {
            telemetry.UseOtlpExporter();
        }
    }
}
