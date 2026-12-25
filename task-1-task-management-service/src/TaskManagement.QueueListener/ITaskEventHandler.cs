using TaskManagement.Contracts;

namespace TaskManagement.QueueListener;

/// <summary>
/// Does something with a received event.
/// </summary>
internal interface ITaskEventHandler
{
    /// <summary>
    /// Handles one event. The same event may arrive more than once.
    /// </summary>
    /// <param name="taskEvent">Event to handle.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the event has been handled.</returns>
    Task HandleAsync(TaskChangedEvent taskEvent, CancellationToken cancellationToken);
}
