namespace TaskManagement.Infrastructure.Messaging;

/// <summary>
/// The broker cannot be reached or does not answer in time. All events are affected.
/// </summary>
/// <param name="innerException">Original error.</param>
internal sealed class BrokerUnavailableException(Exception innerException)
    : Exception("The message broker is unavailable.", innerException);
