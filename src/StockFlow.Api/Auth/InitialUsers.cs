using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Users;
using StockFlow.Domain.Common;
using StockFlow.Domain.Users;

namespace StockFlow.Api.Auth;

/// <summary>How the first people get in, since there is no sign-up.</summary>
internal static partial class InitialUsers
{
    public const string FirstManagerUserNameKey = "FirstManager:UserName";
    public const string FirstManagerPasswordKey = "FirstManager:Password";

    /// <summary>Public on purpose (README): it opens only a local database with made-up data.</summary>
    public const string TestPassword = "StockFlow-demo-2026";

    public static readonly IReadOnlyList<NewUser> TestUsers =
    [
        new("operador", TestPassword, UserRole.Operator),
        new("comprador", TestPassword, UserRole.Buyer),
        new("gestor", TestPassword, UserRole.Manager),
    ];

    /// <summary>One user of each role. Only for Development.</summary>
    public static async Task CreateTestUsersAsync(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            throw new InvalidOperationException("The test users have a public password and exist only in Development.");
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

    /// <summary>The manager from the configuration, on a database with no users. Without the configuration, does nothing.</summary>
    /// <exception cref="InvalidOperationException">Only one of the two values is set, or one is not valid.</exception>
    public static async Task CreateFirstManagerAsync(this WebApplication app)
    {
        var userName = app.Configuration[FirstManagerUserNameKey];
        var password = app.Configuration[FirstManagerPasswordKey];
        if (string.IsNullOrWhiteSpace(userName) && string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException($"Set both '{FirstManagerUserNameKey}' and '{FirstManagerPasswordKey}', or neither.");
        }

        try
        {
            if (await SendAsync(app, new CreateFirstManagerCommand(userName, password)))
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
