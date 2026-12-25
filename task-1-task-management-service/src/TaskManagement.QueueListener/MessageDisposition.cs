namespace TaskManagement.QueueListener;

/// <summary>
/// What to do with a message after processing.
/// </summary>
internal enum MessageDisposition
{
    /// <summary>The message was handled and can be removed from the queue.</summary>
    Acknowledge,

    /// <summary>The message can never be handled and belongs in the dead-letter queue.</summary>
    DeadLetter,
}
