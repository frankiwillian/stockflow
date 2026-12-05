using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace StockFlow.Api.Observability;

internal static class ReadinessEndpoint
{
    public static void MapReadiness(this WebApplication app)
    {
        // Outside the developer's machine anyone may call it: the status is enough for the platform, and which
        // dependency is down stays in the logs. Health:ShowDetails turns the detail on in a host that is not
        // Development.
        var showDetails = app.Configuration.GetValue("Health:ShowDetails", app.Environment.IsDevelopment());

        app.MapGet(RequestLogLevel.ReadyPath, async (HttpContext context, Readiness readiness) =>
        {
            var report = await readiness.CheckAsync(context.RequestAborted);
            context.Response.StatusCode = report.Status is HealthStatus.Unhealthy
                ? StatusCodes.Status503ServiceUnavailable
                : StatusCodes.Status200OK;
            context.Response.Headers.CacheControl = "no-store";

            await (showDetails
                ? HealthResponseWriter.WriteAsync(context, report)
                : context.Response.WriteAsJsonAsync(new { status = report.Status.ToString() }, context.RequestAborted));
        })
        .AllowAnonymous()
        .ExcludeFromDescription();
    }
}
