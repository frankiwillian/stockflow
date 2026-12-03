using StockFlow.Application.Common.Caching;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Common;

namespace StockFlow.Application.Common.Behaviors;

/// <summary>Answers a <see cref="ICachedQuery"/> from the cache, and invalidates it after a <see cref="IInvalidatesCache"/>.</summary>
internal sealed class CachingBehavior<TRequest, TResponse>(IQueryCache cache, CacheOutcome outcome, TimeProvider clock)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> HandleAsync(TRequest request, Func<Task<TResponse>> nextStep, CancellationToken cancellationToken)
    {
        if (request is ICachedQuery query)
        {
            return await AnswerAsync(query, nextStep, cancellationToken);
        }

        if (request is not IInvalidatesCache command)
        {
            return await nextStep();
        }

        TResponse response;
        try
        {
            response = await nextStep();
        }
        catch (Exception exception) when (exception is not (DomainException or NotFoundException))
        {
            // Only a refusal proves that nothing changed. In a timeout, a client that gave up or a conflict after the
            // database repeated the command, the change may have been saved.
            await cache.InvalidateAsync(command.InvalidatedCacheGroups);
            throw;
        }

        await cache.InvalidateAsync(command.InvalidatedCacheGroups);
        return response;
    }

    private async Task<TResponse> AnswerAsync(ICachedQuery query, Func<Task<TResponse>> nextStep, CancellationToken cancellationToken)
    {
        var key = query.GetCacheKey(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        var lookup = await cache.FindAsync<TResponse>(query.CacheGroup, key, cancellationToken);
        outcome.IsHit = lookup.IsHit;
        if (lookup.IsHit)
        {
            return lookup.Value!;
        }

        var response = await nextStep();
        if (lookup.Slot is { } slot)
        {
            await cache.StoreAsync(slot, response, cancellationToken);
        }

        return response;
    }
}
