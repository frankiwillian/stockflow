using StockFlow.Api.Hosting;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Users;
using StockFlow.Domain.Common;
using StockFlow.Domain.Users;

namespace StockFlow.Api.Auth;

/// <summary>How the first people get in, since there is no sign-up.</summary>
internal static partial class InitialUsers
{
    public const string FirstManagerCompanyKey = "FirstManager:Company";
    public const string FirstManagerUserNameKey = "FirstManager:UserName";
    public const string FirstManagerPasswordKey = "FirstManager:Password";

    /// <summary>Public on purpose (README): it opens only a local database with made-up data.</summary>
    public const string TestPassword = "StockFlow-demo-2026";

    /// <summary>Also the name that the migration gives to the owner of the data from before there were companies.</summary>
    public const string FirstTestCompany = "Empresa 1";

    public const string SecondTestCompany = "Empresa 2";

    public static readonly IReadOnlyList<NewUser> TestUsers =
    [
        new(FirstTestCompany, "operador", TestPassword, UserRole.Operator),
        new(FirstTestCompany, "comprador", TestPassword, UserRole.Buyer),
        new(FirstTestCompany, "gestor", TestPassword, UserRole.Manager),
        new(SecondTestCompany, "gestor2", TestPassword, UserRole.Manager),
    ];

    /// <summary>One user of each role in the first company, and a manager in the second. Only for Development and the demonstration.</summary>
    public static async Task CreateTestUsersAsync(this WebApplication app)
    {
        if (!app.Environment.HasTestUsers())
        {
            throw new InvalidOperationException("The test users have a public password and exist only in Development and in the demonstration.");
        }

        try
        {
            await SendAsync(app, new CreateMissingUsersCommand(TestUsers));
        }
        catch (ConflictException)
        {
            // Another instance, starting at the same time on the same database, has just created them.
        }
    }

    /// <summary>The manager from the configuration and their company, on a database with no users. Without the configuration, does nothing.</summary>
    /// <exception cref="InvalidOperationException">Only some of the three values are set, or one is not valid.</exception>
    public static async Task CreateFirstManagerAsync(this WebApplication app)
    {
        var company = app.Configuration[FirstManagerCompanyKey];
        var userName = app.Configuration[FirstManagerUserNameKey];
        var password = app.Configuration[FirstManagerPasswordKey];
        if (string.IsNullOrWhiteSpace(company) && string.IsNullOrWhiteSpace(userName) && string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(company) || string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                $"Set all of '{FirstManagerCompanyKey}', '{FirstManagerUserNameKey}' and '{FirstManagerPasswordKey}', or none.");
        }

        try
        {
            if (await SendAsync(app, new CreateFirstManagerCommand(company, userName, password)))
            {
                LogFirstManagerCreated(app.Logger);
            }
            else
            {
                LogFirstManagerIgnored(app.Logger);
            }
        }
        catch (ConflictException)
        {
            // Another instance, starting at the same time on the same database, has just created the manager.
        }
        catch (RequestValidationException exception)
        {
            throw new InvalidOperationException(
                $"The configuration 'FirstManager' is not valid. {string.Join(" ", exception.Errors.Values.SelectMany(e => e))}", exception);
        }
        catch (DomainException exception)
        {
            throw new InvalidOperationException($"The configuration 'FirstManager' is not valid. {exception.Message}", exception);
        }
    }

    private static async Task<TResponse> SendAsync<TResponse>(WebApplication app, IRequest<TResponse> request)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().SendAsync(request, app.Lifetime.ApplicationStopping);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The first manager was created. Remove 'FirstManager' from the configuration")]
    private static partial void LogFirstManagerCreated(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "'FirstManager' was ignored, because there are users already. Remove it from the configuration")]
    private static partial void LogFirstManagerIgnored(ILogger logger);
}
