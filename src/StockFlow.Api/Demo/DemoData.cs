using StockFlow.Api.Auth;
using StockFlow.Api.Hosting;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Demo;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Users;

namespace StockFlow.Api.Demo;

/// <summary>Made-up data for whoever opens the system for the first time, so the screens do not start empty.</summary>
internal static partial class DemoData
{
    /// <summary>On in the launch profiles, so `dotnet run` has the data and the tests do not.</summary>
    public const string EnabledKey = "DemoData:Enabled";

    /// <summary>Fills the company of the test users, if it has no products. Without the configuration, does nothing.</summary>
    /// <exception cref="InvalidOperationException">It is on outside Development, where the database may be a real one.</exception>
    public static async Task LoadDemoDataAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>(EnabledKey))
        {
            return;
        }

        if (!app.Environment.HasTestUsers())
        {
            throw new InvalidOperationException($"'{EnabledKey}' works only in Development and in the demonstration. Remove it from the configuration.");
        }

        var stopping = app.Lifetime.ApplicationStopping;
        await using var scope = app.Services.CreateAsyncScope();
        var company = await scope.ServiceProvider.GetRequiredService<ICompanyRepository>().GetByNameAsync(InitialUsers.FirstTestCompany, stopping)
            ?? throw new InvalidOperationException($"The company '{InitialUsers.FirstTestCompany}' was not found. The test users create it.");
        scope.ServiceProvider.GetRequiredService<TenantContext>().Set(company.Id);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        try
        {
            if (!await sender.SendAsync(new LoadDemoDataCommand(), stopping))
            {
                return;
            }

            LogLoaded(app.Logger, company.Name);

            // The same as the nightly job, so the classes and the open suggestions do not wait for 2 in the morning.
            // If the Api stops before it, the job does it.
            await sender.SendAsync(new RecalculateReplenishmentCommand(), stopping);
        }
        catch (ConflictException exception)
        {
            // Another instance, starting at the same time on the same database, has just done it. Anything else is a defect.
            LogConflict(app.Logger, exception.Code, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The demonstration data was loaded into '{Company}'")]
    private static partial void LogLoaded(ILogger logger, string company);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The demonstration data had a conflict ({Code}). It is expected only when another instance of the Api starts at the same time")]
    private static partial void LogConflict(ILogger logger, string code, Exception exception);
}
