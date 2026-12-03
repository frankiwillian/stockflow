using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using StockFlow.Application.Common;
using StockFlow.Infrastructure.Security;

namespace StockFlow.Api.Auth;

internal static partial class AuthExtensions
{
    public const string LoginRateLimit = "login";

    /// <summary>Attempts per minute from one address. Right passwords count too.</summary>
    public const int LoginAttemptsPerMinute = 10;

    public static IServiceCollection AddApiAuth(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<ICurrentUser, HttpCurrentUser>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<JwtSigningKey>((options, key) =>
        {
            // Keeps the names of the claims as they are in the token.
            options.MapInboundClaims = false;
            options.Events = new JwtBearerEvents { OnTokenValidated = TokenCompany.SetTenantAsync };
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = JwtNames.Issuer,
                ValidAudience = JwtNames.Audience,
                IssuerSigningKey = key.SecurityKey,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                NameClaimType = AccessTokenClaims.UserName,
                RoleClaimType = AccessTokenClaims.Role,
                // The default is 5 minutes, a third of the life of the token.
                ClockSkew = TimeSpan.FromSeconds(30),
            };
        });

        var authorization = services.AddAuthorizationBuilder()
            // An endpoint that forgets its policy asks for a login instead of being open.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        foreach (var (policy, roles) in Policies.Roles)
        {
            authorization.AddPolicy(policy, builder => builder.RequireRole(roles.Select(role => role.ToString())));
        }

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };
            options.AddPolicy(LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = LoginAttemptsPerMinute, Window = TimeSpan.FromMinutes(1) }));
        });

        return services;
    }

    /// <exception cref="InvalidOperationException">The key is too short, or missing outside Development.</exception>
    public static void CheckSigningKey(this WebApplication app)
    {
        if (app.Services.GetRequiredService<JwtSigningKey>().IsGenerated)
        {
            LogGeneratedKey(app.Logger, JwtSigningKey.ConfigurationKey);
        }
    }

    /// <summary>The stable <c>code</c> of the answers that the framework gives before any handler runs.</summary>
    public static string? ProblemCodeFor(int? status) => status switch
    {
        StatusCodes.Status401Unauthorized => "auth.unauthenticated",
        StatusCodes.Status403Forbidden => "auth.forbidden",
        StatusCodes.Status429TooManyRequests => "auth.too_many_attempts",
        _ => null,
    };

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "'{Key}' is not set, so a key was generated for this run: log in again after restarting the Api")]
    private static partial void LogGeneratedKey(ILogger logger, string key);
}
