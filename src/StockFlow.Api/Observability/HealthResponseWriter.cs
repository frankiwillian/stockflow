using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace StockFlow.Api.Observability;

/// <summary>
/// Writes the health report as JSON: overall status plus one entry per dependency, so a person
/// (or a probe) sees at once which one is down. Exception details stay in the logs.
/// </summary>
internal static class HealthResponseWriter
{
    private const string FailedWithoutDescription = "Check failed; see the logs.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";

        var body = new
        {
            status = report.Status.ToString(),
            totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds),
            checks = report.Entries.ToDictionary(
                entry => entry.Key,
                entry => new
                {
                    status = entry.Value.Status.ToString(),
                    durationMs = Math.Round(entry.Value.Duration.TotalMilliseconds),
                    description = DescribeSafely(entry.Value),
                }),
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(body, Json), context.RequestAborted);
    }

    // When a check throws, the health service copies the exception message into the description.
    // Only descriptions written on purpose by the checks are shown.
    private static string? DescribeSafely(HealthReportEntry entry) =>
        entry.Exception is { } exception && entry.Description == exception.Message
            ? FailedWithoutDescription
            : entry.Description;
}
