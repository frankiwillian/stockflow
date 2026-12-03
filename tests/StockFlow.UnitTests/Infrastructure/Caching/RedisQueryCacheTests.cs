using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Caching;
using StockFlow.Infrastructure.Caching;

namespace StockFlow.UnitTests.Infrastructure.Caching;

public class RedisQueryCacheTests
{
    [Fact]
    public async Task WithoutACompany_ShouldFailEvenWithoutRedis()
    {
        await using var redis = new RedisConnection(new ConfigurationBuilder().Build());
        var cache = new RedisQueryCache(
            redis, new RedisPause(TimeProvider.System), new PendingInvalidations(), new TenantContext(), NullLogger<RedisQueryCache>.Instance);

        await Should.ThrowAsync<InvalidOperationException>(
            () => cache.FindAsync<string>(CacheGroups.Catalog, "key", TestContext.Current.CancellationToken));
        await Should.ThrowAsync<InvalidOperationException>(() => cache.InvalidateAsync([CacheGroups.Catalog]));
    }
}
