namespace StockFlow.Infrastructure.Messaging;

/// <summary>Timings of the messaging infrastructure. Nothing here needs configuration; tests shorten them.</summary>
internal sealed record RabbitMqOptions
{
    /// <summary>Wait before each new attempt of a failed message. After the last one it goes to the dead-letter queue.</summary>
    public IReadOnlyList<TimeSpan> RetryDelays { get; init; } =
        [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)];

    /// <summary>Wait before connecting again when the broker is down or the connection is lost.</summary>
    public TimeSpan ReconnectDelay { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>The delay before the next attempt, or null when the attempts are over.</summary>
    /// <param name="retriesSoFar">How many times the message was already retried.</param>
    public TimeSpan? NextRetryDelay(int retriesSoFar) =>
        retriesSoFar < RetryDelays.Count ? RetryDelays[retriesSoFar] : null;
}
