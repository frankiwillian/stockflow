using StockFlow.Application.Common.Caching;

namespace StockFlow.Api.Observability;

/// <summary>Says in <c>X-Cache</c> if the answer came from the cache (HIT) or from the database (MISS). Absent when the endpoint has no cache.</summary>
internal sealed class CacheHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Cache";

    public Task InvokeAsync(HttpContext context, CacheOutcome outcome)
    {
        context.Response.OnStarting(() =>
        {
            if (outcome.IsHit is { } isHit)
            {
                context.Response.Headers[HeaderName] = isHit ? "HIT" : "MISS";
            }

            return Task.CompletedTask;
        });

        return next(context);
    }
}
