namespace TaskManagement.Infrastructure.Messaging;

/// <summary>
/// One particular event could not be published.
/// </summary>
/// <param name="message">Kind of the error. It is stored in the outbox, so it must not contain message content.</param>
/// <param name="innerException">Original error, if any.</param>
internal sealed class EventPublishException(string message, Exception? innerException = null)
    : Exception(message, innerException);
