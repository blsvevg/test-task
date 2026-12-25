namespace TaskManagement.Infrastructure.Outbox;

/// <summary>
/// Summary of one batch.
/// </summary>
/// <param name="Claimed">Number of events taken from the outbox.</param>
/// <param name="Published">Number of events confirmed by the broker.</param>
/// <param name="BrokerAvailable">Whether the broker could be reached.</param>
internal readonly record struct DispatchResult(int Claimed, int Published, bool BrokerAvailable)
{
    /// <summary>Nothing was waiting.</summary>
    public static DispatchResult Empty => new(0, 0, BrokerAvailable: true);
}
