using StockFlow.Api.Observability;

namespace StockFlow.Api.Hosting;

/// <summary>Lets the panel call the Api from another domain, as in the public demonstration (ADR 0015).</summary>
internal static class PanelCors
{
    public const string AllowedOriginsKey = "Cors:AllowedOrigins";

    /// <summary>Without origins in the configuration, no other site may call the Api.</summary>
    public static IServiceCollection AddPanelCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection(AllowedOriginsKey).Get<string[]>() ?? [];
        return services.AddCors(options => options.AddDefaultPolicy(policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            // The token goes in a header, so the browser never needs to send cookies.
            .WithExposedHeaders(CorrelationId.HeaderName, "Retry-After", CacheHeaderMiddleware.HeaderName)));
    }
}
