using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using AuthenticationHeaderValue = System.Net.Http.Headers.AuthenticationHeaderValue;

namespace StockFlow.Api.Jobs;

/// <summary>HTTP Basic: the browser itself asks for the user and the password, because a page cannot send the JWT.</summary>
internal sealed class JobsDashboardAuthenticationHandler(
    JobsDashboardAccess access,
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "JobsDashboard";

    private const string BasicScheme = "Basic";

    private string Address => Context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (ReadCredentials() is not { } credentials)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (access.IsBlocked(Address) || !access.Verify(credentials.UserName, credentials.Password, Address))
        {
            return Task.FromResult(AuthenticateResult.Fail("Wrong user or password, or too many attempts."));
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, credentials.UserName)], SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (access.IsBlocked(Address))
        {
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            Response.Headers.RetryAfter = "60";
            return Task.CompletedTask;
        }

        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = $"{BasicScheme} realm=\"StockFlow jobs\", charset=\"UTF-8\"";
        return Task.CompletedTask;
    }

    private (string UserName, string Password)? ReadCredentials()
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers[HeaderNames.Authorization], out var header)
            || !BasicScheme.Equals(header.Scheme, StringComparison.OrdinalIgnoreCase)
            || header.Parameter is null)
        {
            return null;
        }

        try
        {
            var parts = Encoding.UTF8.GetString(Convert.FromBase64String(header.Parameter)).Split(':', 2);
            return parts.Length == 2 ? (parts[0], parts[1]) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
