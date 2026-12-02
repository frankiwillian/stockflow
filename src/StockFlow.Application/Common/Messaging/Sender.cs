using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace StockFlow.Application.Common.Messaging;

/// <summary>
/// Resolves the handler and the behaviors of a request from the current DI scope.
/// The static request type is only known at run time, so a typed dispatcher is built once per
/// request type (one reflection call) and cached; every later call is a dictionary lookup.
/// </summary>
internal sealed class Sender(IServiceProvider services) : ISender
{
    public Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var dispatcher = DispatcherCache<TResponse>.Dispatchers.GetOrAdd(
            request.GetType(),
            static requestType => (Dispatcher<TResponse>)Activator.CreateInstance(
                typeof(Dispatcher<,>).MakeGenericType(requestType, typeof(TResponse)))!);

        return dispatcher.DispatchAsync(request, services, cancellationToken);
    }

    // One cache per response type: the stored dispatcher always matches TResponse, so no cast can fail.
    private static class DispatcherCache<TResponse>
    {
        public static readonly ConcurrentDictionary<Type, Dispatcher<TResponse>> Dispatchers = new();
    }

    private abstract class Dispatcher<TResponse>
    {
        public abstract Task<TResponse> DispatchAsync(
            IRequest<TResponse> request,
            IServiceProvider services,
            CancellationToken cancellationToken);
    }

#pragma warning disable CA1812 // Instantiated through Activator.CreateInstance above.
    private sealed class Dispatcher<TRequest, TResponse> : Dispatcher<TResponse>
#pragma warning restore CA1812
        where TRequest : IRequest<TResponse>
    {
        public override Task<TResponse> DispatchAsync(
            IRequest<TResponse> request,
            IServiceProvider services,
            CancellationToken cancellationToken)
        {
            var typedRequest = (TRequest)request;
            var handler = services.GetService<IRequestHandler<TRequest, TResponse>>()
                ?? throw new InvalidOperationException($"No handler is registered for {typeof(TRequest).Name}.");

            Func<Task<TResponse>> next = () => handler.HandleAsync(typedRequest, cancellationToken);

            // Wrap from the last registered behavior to the first, so the first one runs outermost.
            foreach (var behavior in services.GetServices<IPipelineBehavior<TRequest, TResponse>>().Reverse())
            {
                var inner = next;
                next = () => behavior.HandleAsync(typedRequest, inner, cancellationToken);
            }

            return next();
        }
    }
}
