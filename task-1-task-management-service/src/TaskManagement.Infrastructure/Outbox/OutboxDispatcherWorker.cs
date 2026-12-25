using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TaskManagement.Application.Persistence;

namespace TaskManagement.Infrastructure.Outbox;

/// <summary>
/// Runs the dispatcher for as long as the service runs.
/// </summary>
/// <param name="scopeFactory">Creates a scope, and thus a database context, per batch.</param>
/// <param name="options">Settings.</param>
/// <param name="timeProvider">Clock.</param>
/// <param name="logger">Logger.</param>
internal sealed partial class OutboxDispatcherWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxDispatcherWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var failures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = await DispatchAsync(stoppingToken);
                failures = result.BrokerAvailable ? 0 : failures + 1;
                if (result is { BrokerAvailable: true, Published: > 0 })
                {
                    // More may be waiting: a full batch, or the next event of a task just published.
                    continue;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // Typically the database is unreachable. The worker must survive, or events would stop silently.
                failures++;
                LogBatchFailed(logger, exception);
            }

            var delay = failures == 0
                ? options.Value.PollingInterval
                : ExponentialBackoff.GetDelay(failures, options.Value.MaxRetryDelay);

            try
            {
                await Task.Delay(delay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task<DispatchResult> DispatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>();
        return await dispatcher.DispatchBatchAsync(cancellationToken);
    }

    [LoggerMessage(EventId = 2010, Level = LogLevel.Error, Message = "Outbox batch failed; will be repeated")]
    private static partial void LogBatchFailed(ILogger logger, Exception exception);
}
