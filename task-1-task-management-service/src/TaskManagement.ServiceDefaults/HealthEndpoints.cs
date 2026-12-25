using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace TaskManagement.ServiceDefaults;

/// <summary>
/// Health endpoints that are the same in every service.
/// </summary>
internal static class HealthEndpoints
{
    /// <summary>Common start of all health endpoints.</summary>
    public const string BasePath = "/health";

    /// <summary>
    /// Maps <c>/health/live</c>, which only shows that the process responds, and <c>/health/ready</c>, which also
    /// checks everything tagged <c>ready</c>.
    /// </summary>
    /// <param name="app">Application.</param>
    public static void MapHealthEndpoints(this WebApplication app)
    {
        app.MapHealthChecks($"{BasePath}/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks($"{BasePath}/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(ServiceDefaultsExtensions.ReadyTag),
        });
    }
}
