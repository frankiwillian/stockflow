using Hangfire;
using Microsoft.AspNetCore.Authentication;

namespace StockFlow.Api.Jobs;

/// <summary>The Hangfire dashboard, to see the jobs that the Worker runs and to run one at once (ADR 0011).</summary>
internal static class JobsDashboardExtensions
{
    public const string Path = "/jobs";

    public const string PolicyName = "JobsDashboard";

    public static IServiceCollection AddJobsDashboard(this IServiceCollection services)
    {
        services.AddSingleton(provider => JobsDashboardAccess.Create(
            provider.GetRequiredService<IConfiguration>(),
            provider.GetRequiredService<IHostEnvironment>().IsDevelopment()));

        // The browser sends the password by itself, so without this token another site could press the buttons.
        services.AddAntiforgery();

        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, JobsDashboardAuthenticationHandler>(JobsDashboardAuthenticationHandler.SchemeName, null);
        services.AddAuthorizationBuilder().AddPolicy(PolicyName, policy => policy
            .AddAuthenticationSchemes(JobsDashboardAuthenticationHandler.SchemeName)
            .RequireAuthenticatedUser());

        return services;
    }

    /// <summary>Does nothing outside Development without the configuration of the dashboard.</summary>
    /// <exception cref="InvalidOperationException">The configuration of the dashboard is not valid.</exception>
    public static void MapJobsDashboard(this WebApplication app)
    {
        if (!app.Services.GetRequiredService<JobsDashboardAccess>().IsEnabled)
        {
            return;
        }

        var options = new DashboardOptions
        {
            // The policy takes the place of the default, which lets in whoever is on the same machine.
            Authorization = [],
            DashboardTitle = "StockFlow jobs",
            DisplayStorageConnectionString = false,
            // "Back to site" goes to Swagger, which only exists in Development.
            AppPath = app.Environment.IsDevelopment() ? "/" : null,
        };
        app.MapHangfireDashboard(Path, options).RequireAuthorization(PolicyName);
    }
}
