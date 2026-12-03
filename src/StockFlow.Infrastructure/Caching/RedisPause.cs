namespace StockFlow.Infrastructure.Caching;

/// <summary>After a failure, the queries leave Redis alone for a while, so they do not all wait for it.</summary>
internal sealed class RedisPause(TimeProvider clock)
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(5);

    private long _until;

    public bool IsActive => clock.GetUtcNow().UtcTicks < Interlocked.Read(ref _until);

    /// <returns>False when there was already a pause.</returns>
    public bool Start()
    {
        var now = clock.GetUtcNow();
        return Interlocked.Exchange(ref _until, now.Add(Duration).UtcTicks) <= now.UtcTicks;
    }
}
