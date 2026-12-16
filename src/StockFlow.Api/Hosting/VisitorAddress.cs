using Microsoft.AspNetCore.HttpOverrides;

namespace StockFlow.Api.Hosting;

/// <summary>
/// Where the address of each visitor comes from behind the proxy of the host, for the login limit.
/// ASPNETCORE_FORWARDEDHEADERS_ENABLED=true turns the reading on, and by default it takes the last address of
/// X-Forwarded-For, the one that the proxy adds. Render goes through Cloudflare, and its own proxies come after the
/// visitor in that header. There the visitor comes from True-Client-IP, which Cloudflare always writes (ADR 0016).
/// </summary>
internal static class VisitorAddress
{
    public const string HeaderKey = "ForwardedHeaders:ForwardedForHeaderName";

    public static IServiceCollection AddVisitorAddress(this IServiceCollection services, IConfiguration configuration) =>
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            if (configuration[HeaderKey] is { Length: > 0 } header)
            {
                options.ForwardedForHeaderName = header;
            }
        });
}
