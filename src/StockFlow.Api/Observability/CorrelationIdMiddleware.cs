using Serilog.Context;
using StockFlow.Application.Common;

namespace StockFlow.Api.Observability;

/// <summary>
/// Reads <c>X-Correlation-Id</c> (or creates one), returns it in the response and adds it
/// to every log written while the request runs.
/// </summary>
internal sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, CorrelationContext correlation)
    {
        var incoming = context.Request.Headers[CorrelationId.HeaderName].ToString();
        var correlationId = CorrelationId.IsValid(incoming) ? incoming : CorrelationId.New();

        context.Items[CorrelationId.LogProperty] = correlationId;
        correlation.CorrelationId = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationId.HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty(CorrelationId.LogProperty, correlationId))
        {
            await next(context);
        }
    }
}

internal static class CorrelationIdExtensions
{
    public static string? GetCorrelationId(this HttpContext context) =>
        context.Items.TryGetValue(CorrelationId.LogProperty, out var value) ? value as string : null;
}
