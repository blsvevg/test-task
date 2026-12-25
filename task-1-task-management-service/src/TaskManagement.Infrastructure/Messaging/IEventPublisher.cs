using TaskManagement.Contracts;

namespace TaskManagement.Infrastructure.Messaging;

/// <summary>
/// Sends events to the broker.
/// </summary>
internal interface IEventPublisher
{
    /// <summary>
    /// Sends an event and waits until the broker has safely taken it over.
    /// </summary>
    /// <param name="taskEvent">Event, used for routing and headers.</param>
    /// <param name="body">The event as UTF-8 JSON.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the broker has confirmed the event.</returns>
    /// <exception cref="BrokerUnavailableException">The broker cannot be reached or does not answer.</exception>
    /// <exception cref="EventPublishException">The broker did not accept this event.</exception>
    Task PublishAsync(TaskChangedEvent taskEvent, ReadOnlyMemory<byte> body, CancellationToken cancellationToken);
}
