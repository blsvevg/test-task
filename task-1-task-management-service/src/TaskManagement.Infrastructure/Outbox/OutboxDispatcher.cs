using System.Diagnostics;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TaskManagement.Application.Persistence;
using TaskManagement.Contracts;
using TaskManagement.Infrastructure.Messaging;

namespace TaskManagement.Infrastructure.Outbox;

/// <summary>
/// Publishes waiting events, one batch at a time.
/// </summary>
/// <remarks>
/// Several instances may run in parallel. Rows are locked while they are published, and other instances skip locked
/// rows. Only the oldest waiting event of each task is taken, so events of one task never overtake each other.
/// If the process stops between publishing and saving, the event is published again: delivery is at least once.
/// </remarks>
/// <param name="dbContext">Database.</param>
/// <param name="publisher">Broker.</param>
/// <param name="options">Settings.</param>
/// <param name="timeProvider">Clock.</param>
/// <param name="logger">Logger.</param>
internal sealed partial class OutboxDispatcher(
    TaskManagementDbContext dbContext,
    IEventPublisher publisher,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxDispatcher> logger) : IOutboxDispatcher
{
    /// <summary>Source of the spans that connect publishing with the original request.</summary>
    private static readonly ActivitySource Source = new(ActivitySourceName);

    /// <summary>Name to register with the tracing setup.</summary>
    internal const string ActivitySourceName = "TaskManagement.Outbox";

    /// <inheritdoc />
    public Task<DispatchResult> DispatchBatchAsync(CancellationToken cancellationToken)
    {
        // Retries on transient errors are enabled, so EF Core requires the whole transaction to be repeatable.
        var strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(DispatchInTransactionAsync, cancellationToken);
    }

    private async Task<DispatchResult> DispatchInTransactionAsync(CancellationToken cancellationToken)
    {
        dbContext.ChangeTracker.Clear();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var messages = await ClaimAsync(cancellationToken);
        if (messages.Count == 0)
        {
            return DispatchResult.Empty;
        }

        var published = 0;
        var brokerAvailable = true;
        foreach (var message in messages)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                await PublishAsync(message, cancellationToken);
                message.MarkPublished(timeProvider.GetUtcNow());
                published++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (BrokerUnavailableException exception)
            {
                // Not the fault of this event. Leave the rest of the batch untouched and let the caller wait.
                LogBrokerUnavailable(logger, exception);
                brokerAvailable = false;
                break;
            }
            catch (EventPublishException exception)
            {
                message.MarkFailed(exception.Message, timeProvider.GetUtcNow(), options.Value.MaxRetryDelay);
                LogPublishFailed(logger, message.TaskId, message.TaskVersion, message.Attempts, message.NextAttemptAt, exception);
            }
        }

        // Not cancellable: what the broker confirmed must be recorded, or it would be sent again after a restart.
        await dbContext.SaveChangesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return new DispatchResult(messages.Count, published, brokerAvailable);
    }

    private Task<List<OutboxMessage>> ClaimAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return dbContext.OutboxMessages
            .FromSql($"""
                SELECT o.*
                FROM outbox_messages AS o
                WHERE o.processed_at IS NULL
                  AND o.next_attempt_at <= {now}
                  AND NOT EXISTS (
                      SELECT 1
                      FROM outbox_messages AS earlier
                      WHERE earlier.task_id = o.task_id
                        AND earlier.task_version < o.task_version
                        AND earlier.processed_at IS NULL)
                ORDER BY o.id
                LIMIT {options.Value.BatchSize}
                FOR UPDATE OF o SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);
    }

    private async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        var body = Encoding.UTF8.GetBytes(message.Payload);
        var taskEvent = TaskEventSerializer.TryDeserialize(body)
            ?? throw new EventPublishException("The stored event cannot be read.");

        ActivityContext.TryParse(message.TraceParent, traceState: null, isRemote: true, out var parent);
        using var activity = Source.StartActivity("outbox dispatch", ActivityKind.Internal, parent);
        activity?.SetTag("task.id", message.TaskId);
        activity?.SetTag("task.version", message.TaskVersion);

        await publisher.PublishAsync(taskEvent, body, cancellationToken);
    }

    [LoggerMessage(EventId = 2000, Level = LogLevel.Warning, Message = "Broker unavailable; events stay in the outbox")]
    private static partial void LogBrokerUnavailable(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 2001, Level = LogLevel.Error, Message = "Event for task {TaskId} version {TaskVersion} not published after {Attempts} attempt(s); next attempt at {NextAttemptAt}")]
    private static partial void LogPublishFailed(ILogger logger, Guid taskId, int taskVersion, int attempts, DateTimeOffset nextAttemptAt, Exception exception);
}
