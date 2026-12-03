namespace StockFlow.Application.Common.Caching;

/// <summary>
/// Answers of the company in the scope. It never fails because the cache is down: then it finds nothing, and the
/// answer comes from the database.
/// </summary>
public interface IQueryCache
{
    /// <exception cref="InvalidOperationException">The scope has no company.</exception>
    Task<CacheLookup<T>> FindAsync<T>(string group, string key, CancellationToken cancellationToken);

    /// <param name="slot">
    /// From the lookup made before reading the database. If the group was invalidated since then, nobody finds the value.
    /// </param>
    /// <param name="value">The answer.</param>
    /// <param name="cancellationToken">Stops waiting for the cache.</param>
    Task StoreAsync<T>(string slot, T value, CancellationToken cancellationToken);

    /// <summary>Makes every answer of the groups old, whatever the key.</summary>
    /// <exception cref="InvalidOperationException">The scope has no company.</exception>
    Task InvalidateAsync(IReadOnlyCollection<string> groups);
}

/// <param name="IsHit">Whether there was an answer.</param>
/// <param name="Value">The answer, when there was one.</param>
/// <param name="Slot">Where to store the answer. Null when the cache is not available.</param>
public sealed record CacheLookup<T>(bool IsHit, T? Value, string? Slot);

/// <summary>Where the answer of the current request came from, for the host to tell. One per scope.</summary>
public sealed class CacheOutcome
{
    /// <summary>Null when the request does not use the cache.</summary>
    public bool? IsHit { get; set; }
}
