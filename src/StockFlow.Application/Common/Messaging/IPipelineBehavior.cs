namespace StockFlow.Application.Common.Messaging;

/// <summary>
/// Runs around every handler, such as logging or validation. Behaviors run in the order they are
/// registered: the first one registered is the outermost.
/// </summary>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <param name="request">The request being handled.</param>
    /// <param name="nextStep">The next behavior, or the handler itself. Not calling it short-circuits the request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<TResponse> HandleAsync(TRequest request, Func<Task<TResponse>> nextStep, CancellationToken cancellationToken);
}
