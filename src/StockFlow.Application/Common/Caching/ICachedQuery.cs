namespace StockFlow.Application.Common.Caching;

/// <summary>A query whose answer is kept in the cache, per company, until a command invalidates its group (ADR 0012).</summary>
public interface ICachedQuery
{
    /// <summary>One of <see cref="CacheGroups"/>. What is invalidated together.</summary>
    string CacheGroup { get; }

    /// <summary>Everything that changes the answer, besides the company and the data.</summary>
    /// <param name="today">Today in Brasília, for the answers that depend on it.</param>
    string GetCacheKey(DateOnly today);
}

/// <summary>A command that makes cached answers old when it succeeds.</summary>
public interface IInvalidatesCache
{
    IReadOnlyCollection<string> InvalidatedCacheGroups { get; }
}

public static class CacheGroups
{
    /// <summary>Changes with the products.</summary>
    public const string Catalog = "catalog";

    /// <summary>Changes with the shipments, and with the cost, the name and the existence of each product.</summary>
    public const string AbcReport = "abc-report";
}
