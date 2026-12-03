using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Caching;

namespace StockFlow.Infrastructure.Caching;

/// <summary>
/// Keeps the answers in Redis (ADR 0012). Each group of a company has a random version, which is part of the key of
/// its answers. Invalidating deletes the version, so the old answers are out of reach at once and expire later.
/// </summary>
internal sealed partial class RedisQueryCache(
    RedisConnection redis,
    RedisPause pause,
    PendingInvalidations pending,
    TenantContext tenant,
    ILogger<RedisQueryCache> logger) : IQueryCache
{
    /// <summary>How long an old answer can last if it could not be invalidated and this process stopped before trying again.</summary>
    public static readonly TimeSpan AnswerLifetime = TimeSpan.FromMinutes(10);

    // Only to clean up after a company that stopped using the system: losing a version is the same as invalidating.
    private static readonly TimeSpan VersionLifetime = TimeSpan.FromDays(1);

    // Changes with every build of the answers, so a new version of the system does not read the JSON of the old one.
    private static readonly string Build = typeof(IQueryCache).Assembly.ManifestModule.ModuleVersionId.ToString("N");

    public async Task<CacheLookup<T>> FindAsync<T>(string group, string key, CancellationToken cancellationToken)
    {
        var versionKey = VersionKey(group);
        if (!redis.IsConfigured || pause.IsActive)
        {
            return new CacheLookup<T>(IsHit: false, Value: default, Slot: null);
        }

        try
        {
            var database = await redis.GetDatabaseAsync(RedisConnection.CommandTimeout, cancellationToken);
            await InvalidatePendingAsync(database, versionKey, cancellationToken);
            var version = await GetVersionAsync(database, versionKey, cancellationToken);
            var slot = $"{Prefix(group)}:{version}:{Build}:{key}";
            var answer = await database.StringGetAsync(slot).WaitAsync(RedisConnection.CommandTimeout, cancellationToken);

            return Read<T>(answer, slot);
        }
        catch (Exception exception) when (IsCacheFailure(exception, cancellationToken))
        {
            Pause(exception);
            return new CacheLookup<T>(IsHit: false, Value: default, Slot: null);
        }
    }

    public async Task StoreAsync<T>(string slot, T value, CancellationToken cancellationToken)
    {
        try
        {
            var database = await redis.GetDatabaseAsync(RedisConnection.CommandTimeout, cancellationToken);
            await database.StringSetAsync(slot, JsonSerializer.Serialize(value), AnswerLifetime).WaitAsync(RedisConnection.CommandTimeout, cancellationToken);
        }
        catch (Exception exception) when (IsCacheFailure(exception, cancellationToken))
        {
            Pause(exception);
        }
    }

    public async Task InvalidateAsync(IReadOnlyCollection<string> groups)
    {
        RedisKey[] versionKeys = [.. groups.Select(group => (RedisKey)VersionKey(group))];
        if (!redis.IsConfigured)
        {
            return;
        }

        // Tried even during a pause: skipping it would leave old answers for when Redis is back.
        try
        {
            var database = await redis.GetDatabaseAsync(RedisConnection.CommandTimeout, CancellationToken.None);
            await database.KeyDeleteAsync(versionKeys).WaitAsync(RedisConnection.CommandTimeout);
        }
        catch (Exception exception) when (IsCacheFailure(exception, CancellationToken.None))
        {
            pending.Add(versionKeys);
            LogNotInvalidated(logger, string.Join(", ", groups), AnswerLifetime.TotalMinutes, exception.GetType().Name);
        }
    }

    private CacheLookup<T> Read<T>(RedisValue answer, string slot)
    {
        try
        {
            if (!answer.IsNull)
            {
                return new CacheLookup<T>(IsHit: true, JsonSerializer.Deserialize<T>((string)answer!), slot);
            }
        }
        catch (JsonException)
        {
            // Redis is fine and only this answer is not, so the one from the database takes its place.
            LogUnreadable(logger, typeof(T).Name);
        }

        return new CacheLookup<T>(IsHit: false, Value: default, slot);
    }

    private async Task InvalidatePendingAsync(IDatabase database, string versionKey, CancellationToken cancellationToken)
    {
        if (pending.Find(versionKey) is { } failure)
        {
            await database.KeyDeleteAsync(versionKey).WaitAsync(RedisConnection.CommandTimeout, cancellationToken);
            pending.Remove(versionKey, failure);
        }
    }

    // Whoever asks first creates the version. Another one at the same time gets the same.
    private static async Task<string> GetVersionAsync(IDatabase database, string versionKey, CancellationToken cancellationToken)
    {
        var current = await database.StringGetAsync(versionKey).WaitAsync(RedisConnection.CommandTimeout, cancellationToken);
        if (!current.IsNull)
        {
            return current!;
        }

        var created = Guid.NewGuid().ToString("N");
        var other = await database
            .StringSetAsync(versionKey, created, VersionLifetime, When.NotExists)
            .WaitAsync(RedisConnection.CommandTimeout, cancellationToken)
            ? RedisValue.Null
            : await database.StringGetAsync(versionKey).WaitAsync(RedisConnection.CommandTimeout, cancellationToken);

        // Invalidated between the two commands: a version that nobody else knows, so the answer is not reused.
        return other.IsNull ? created : other!;
    }

    private string VersionKey(string group) => $"{Prefix(group)}:version";

    private string Prefix(string group) => $"stockflow:{tenant.TenantId:N}:{group}";

    // Only the type goes to the log: the message of the client has the key, and with it what the user searched for.
    private void Pause(Exception exception)
    {
        if (pause.Start())
        {
            LogPaused(logger, RedisPause.Duration.TotalSeconds, exception.GetType().Name);
        }
    }

    // Whatever Redis does, the request goes on without it. Only a client that gave up is not a failure.
    private static bool IsCacheFailure(Exception exception, CancellationToken cancellationToken) =>
        exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested;

    [LoggerMessage(Level = LogLevel.Warning, Message = "The cache failed, so the queries go to the database for {Seconds} s: {Reason}")]
    private static partial void LogPaused(ILogger logger, double seconds, string reason);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The cache of '{Groups}' could not be invalidated. This process tries again before using it, and others can read old answers for up to {Minutes} min: {Reason}")]
    private static partial void LogNotInvalidated(ILogger logger, string groups, double minutes, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The cache had an unreadable {Type}, which is going to be replaced")]
    private static partial void LogUnreadable(ILogger logger, string type);
}
