namespace StockFlow.Infrastructure.Messaging;

/// <summary>Timings of the outbox. Nothing here needs configuration; tests shorten them.</summary>
internal sealed record OutboxOptions
{
    /// <summary>Wait between two looks at the table when there is nothing left to publish.</summary>
    public TimeSpan PollingInterval { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Wait after a failure, such as the broker or the database being down.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>How long a published event stays in the table.</summary>
    public TimeSpan Retention { get; init; } = TimeSpan.FromDays(7);

    /// <summary>How long a consumer remembers an event. A copy that arrives later than this would be handled again.</summary>
    public TimeSpan ProcessedRetention { get; init; } = TimeSpan.FromDays(30);

    public TimeSpan CleanupInterval { get; init; } = TimeSpan.FromHours(1);
}
