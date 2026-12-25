using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TaskManagement.QueueListener;

/// <summary>
/// Reports whether the consumer is registered at the broker.
/// </summary>
internal sealed class ConsumerHealthCheck : IHealthCheck
{
    private volatile bool _isConsuming;

    /// <summary>Whether the consumer is currently registered.</summary>
    public bool IsConsuming
    {
        get => _isConsuming;
        set => _isConsuming = value;
    }

    /// <inheritdoc />
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(IsConsuming
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Not connected to the message broker."));
}
