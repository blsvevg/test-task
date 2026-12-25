using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TaskManagement.Application.Persistence;

namespace TaskManagement.Infrastructure.Outbox;

/// <summary>
/// Regularly purges published events and old idempotency records. Waiting events are never purged.
/// </summary>
/// <param name="scopeFactory">Creates a scope, and thus a database context, per run.</param>
/// <param name="options">Settings.</param>
/// <param name="timeProvider">Clock.</param>
/// <param name="logger">Logger.</param>
internal sealed partial class CleanupWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<CleanupWorker> logger) : BackgroundService
{
    /// <summary>
    /// Purges once.
    /// </summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the purge is done.</returns>
    internal async Task CleanUpAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TaskManagementDbContext>();
        var cutoff = timeProvider.GetUtcNow() - options.Value.RetentionPeriod;

        var events = await dbContext.OutboxMessages
            .Where(message => message.ProcessedAt != null && message.ProcessedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        var requests = await dbContext.IdempotencyRecords
            .Where(record => record.CreatedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        if (events + requests > 0)
        {
            LogPurged(logger, events, requests);
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.CleanupInterval, timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await CleanUpAsync(stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    LogCleanupFailed(logger, exception);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    [LoggerMessage(EventId = 2020, Level = LogLevel.Information, Message = "Purged {EventCount} published event(s) and {RequestCount} idempotency record(s)")]
    private static partial void LogPurged(ILogger logger, int eventCount, int requestCount);

    [LoggerMessage(EventId = 2021, Level = LogLevel.Error, Message = "Purge failed; will be repeated")]
    private static partial void LogCleanupFailed(ILogger logger, Exception exception);
}
