namespace StockFlow.Api.Hosting;

/// <summary>
/// The version of the image in each answer, when the image has one. Render keeps the previous version answering until
/// the new one starts, and keeps it if the new one fails: the deploy waits for the version that it published (ADR 0016).
/// </summary>
internal static class VersionHeader
{
    public const string HeaderName = "X-StockFlow-Version";
    public const string VersionKey = "StockFlow:Version";

    public static void UseVersionHeader(this WebApplication app)
    {
        if (app.Configuration[VersionKey] is not { Length: > 0 } version)
        {
            return;
        }

        app.Use((context, next) =>
        {
            // When the answer starts: the exception handler clears the headers before it writes an error.
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[HeaderName] = version;
                return Task.CompletedTask;
            });

            return next(context);
        });
    }
}
