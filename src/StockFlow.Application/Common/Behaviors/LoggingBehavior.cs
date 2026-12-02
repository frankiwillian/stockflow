using System.Diagnostics;
using Microsoft.Extensions.Logging;
using StockFlow.Application.Common.Messaging;

namespace StockFlow.Application.Common.Behaviors;

/// <summary>
/// Logs the name of each request and how long it took. Never the request content, which may carry
/// personal data. Failures are logged as warnings and rethrown: the Api decides the HTTP answer and
/// logs unexpected errors.
/// </summary>
internal sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> HandleAsync(TRequest request, Func<Task<TResponse>> nextStep, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var started = Stopwatch.GetTimestamp();
        try
        {
            var response = await nextStep();
            var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            RequestLog.Handled(logger, requestName, elapsed);
            return response;
        }
        catch (Exception exception)
        {
            var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var exceptionType = exception.GetType().Name;
            RequestLog.Failed(logger, requestName, elapsed, exceptionType);
            throw;
        }
    }
}

internal static partial class RequestLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Handled {RequestName} in {ElapsedMilliseconds:0.0} ms")]
    public static partial void Handled(ILogger logger, string requestName, double elapsedMilliseconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{RequestName} failed after {ElapsedMilliseconds:0.0} ms with {ExceptionType}")]
    public static partial void Failed(ILogger logger, string requestName, double elapsedMilliseconds, string exceptionType);
}
