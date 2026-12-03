using System.Collections.Concurrent;
using StackExchange.Redis;

namespace StockFlow.Infrastructure.Caching;

/// <summary>
/// The invalidations that Redis did not receive. This process repeats each one before it reads that group again, so
/// who changed something while Redis was down does not see the old answer when it is back.
/// </summary>
internal sealed class PendingInvalidations
{
    private readonly ConcurrentDictionary<string, object> _failures = new();

    public void Add(IEnumerable<RedisKey> versionKeys)
    {
        foreach (var key in versionKeys)
        {
            _failures[key.ToString()] = new object();
        }
    }

    /// <returns>The last failure of the key, or null.</returns>
    public object? Find(string versionKey) => _failures.GetValueOrDefault(versionKey);

    /// <summary>Forgets the failure, unless another one happened while the first was being repeated.</summary>
    public void Remove(string versionKey, object failure) => _failures.TryRemove(new KeyValuePair<string, object>(versionKey, failure));
}
