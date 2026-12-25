using TaskManagement.Contracts;

namespace TaskManagement.Application.Abstractions;

/// <summary>
/// Tells the synchronous listener about a change that has already been saved.
/// </summary>
public interface ITaskChangeNotifier
{
    /// <summary>
    /// Sends the event and waits for the answer.
    /// </summary>
    /// <remarks>
    /// Best effort: implementations must limit the waiting time and must not throw, because the change is already
    /// saved and the user's request has succeeded. There is no cancellation token on purpose: a client that
    /// disconnects after the save must not suppress the notification.
    /// </remarks>
    /// <param name="taskEvent">Event to send.</param>
    /// <returns>A task that completes when the listener answered or the attempt was given up.</returns>
    Task NotifyAsync(TaskChangedEvent taskEvent);
}
