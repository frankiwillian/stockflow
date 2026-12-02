using Serilog.Events;

namespace StockFlow.Api.Observability;

/// <summary>Level of the one-line-per-request log: health probes stay quiet unless they fail.</summary>
internal static class RequestLogLevel
{
    public const string HealthPath = "/health";

    public static LogEventLevel For(HttpContext context, double elapsedMilliseconds, Exception? exception)
    {
        if (exception is not null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError)
        {
            // An unhealthy /health (503) is expected while a dependency is down: warn, do not flood with errors.
            return context.Request.Path.StartsWithSegments(HealthPath) && exception is null
                ? LogEventLevel.Warning
                : LogEventLevel.Error;
        }

        return context.Request.Path.StartsWithSegments(HealthPath)
            ? LogEventLevel.Debug
            : LogEventLevel.Information;
    }
}
