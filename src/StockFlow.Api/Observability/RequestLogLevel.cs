using Serilog.Events;
using StockFlow.Api.Jobs;

namespace StockFlow.Api.Observability;

/// <summary>Level of the one-line-per-request log: health probes stay quiet unless they fail, and so
/// does the jobs dashboard, which asks for news every two seconds, unless someone uses a button of it.</summary>
internal static class RequestLogLevel
{
    /// <summary>Prefix of <see cref="LivePath"/> and <see cref="ReadyPath"/>.</summary>
    public const string HealthPath = "/health";

    /// <summary>The process answers. It checks nothing, so a dependency that is down does not make the platform restart the Api.</summary>
    public const string LivePath = HealthPath + "/live";

    /// <summary>The Api can do its work: every dependency is checked.</summary>
    public const string ReadyPath = HealthPath + "/ready";

    public static LogEventLevel For(HttpContext context, double elapsedMilliseconds, Exception? exception)
    {
        if (exception is not null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError)
        {
            // An unhealthy /health (503) is expected while a dependency is down: warn, do not flood with errors.
            return context.Request.Path.StartsWithSegments(HealthPath) && exception is null
                ? LogEventLevel.Warning
                : LogEventLevel.Error;
        }

        var isDashboardView = context.Request.Path.StartsWithSegments(JobsDashboardExtensions.Path)
            && context.Response.StatusCode < StatusCodes.Status400BadRequest
            && (HttpMethods.IsGet(context.Request.Method) || context.Request.Path.StartsWithSegments(JobsDashboardExtensions.Path + "/stats"));

        return isDashboardView || context.Request.Path.StartsWithSegments(HealthPath)
            ? LogEventLevel.Debug
            : LogEventLevel.Information;
    }
}
