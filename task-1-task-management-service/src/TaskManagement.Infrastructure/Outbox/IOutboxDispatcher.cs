namespace TaskManagement.Infrastructure.Outbox;

/// <summary>
/// Publishes events from the outbox.
/// </summary>
internal interface IOutboxDispatcher
{
    /// <summary>
    /// Publishes one batch.
    /// </summary>
    /// <param name="cancellationToken">Stops after the current event.</param>
    /// <returns>What was done.</returns>
    Task<DispatchResult> DispatchBatchAsync(CancellationToken cancellationToken);
}
