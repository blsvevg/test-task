using TaskManagement.Contracts;

namespace TaskManagement.QueueListener;

/// <summary>
/// Reads a message, passes the event to the handler and decides what happens to the message.
/// </summary>
/// <remarks>
/// Failures are repeated here instead of returning the message to the queue. That keeps the order of the events and
/// limits the number of attempts independently of the broker.
/// </remarks>
/// <param name="handler">Handler of the events.</param>
/// <param name="timeProvider">Clock.</param>
/// <param name="logger">Logger.</param>
internal sealed partial class TaskEventProcessor(
    ITaskEventHandler handler,
    TimeProvider timeProvider,
    ILogger<TaskEventProcessor> logger)
{
    /// <summary>Number of attempts before a message is given up.</summary>
    internal const int MaxAttempts = 3;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Processes one message.
    /// </summary>
    /// <param name="body">Content of the message.</param>
    /// <param name="cancellationToken">Stops processing; the message then stays in the queue.</param>
    /// <returns>What to do with the message.</returns>
    /// <exception cref="OperationCanceledException">Processing was stopped.</exception>
    public async Task<MessageDisposition> ProcessAsync(ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
    {
        var taskEvent = TaskEventSerializer.TryDeserialize(body.Span);
        if (taskEvent is null)
        {
            // The content is not logged, because it is unknown what it contains.
            LogInvalidMessage(logger, body.Length);
            return MessageDisposition.DeadLetter;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await handler.HandleAsync(taskEvent, cancellationToken);
                return MessageDisposition.Acknowledge;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                LogHandlingFailed(logger, taskEvent.EventId, attempt, MaxAttempts, exception);
                if (attempt == MaxAttempts)
                {
                    return MessageDisposition.DeadLetter;
                }
            }

            await Task.Delay(RetryDelay * attempt, timeProvider, cancellationToken);
        }
    }

    [LoggerMessage(EventId = 5010, Level = LogLevel.Error, Message = "Invalid message of {Length} bytes moved to the dead-letter queue")]
    private static partial void LogInvalidMessage(ILogger logger, int length);

    [LoggerMessage(EventId = 5011, Level = LogLevel.Error, Message = "Handling event {TaskEventId} failed, attempt {Attempt} of {MaxAttempts}")]
    private static partial void LogHandlingFailed(ILogger logger, Guid taskEventId, int attempt, int maxAttempts, Exception exception);
}
