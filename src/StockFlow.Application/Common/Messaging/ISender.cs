namespace StockFlow.Application.Common.Messaging;

/// <summary>The single entry point to the use cases: runs the pipeline behaviors and then the handler.</summary>
public interface ISender
{
    /// <exception cref="InvalidOperationException">No handler is registered for the request type.</exception>
    Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken);
}
