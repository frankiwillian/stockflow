using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using StockFlow.Api.Auth;
using StockFlow.Application.Users;

namespace StockFlow.Api.Jobs;

/// <summary>
/// The user and password of the jobs dashboard (ADR 0011). They are not those of a person of a company, because
/// whoever opens it controls the jobs of every company.
/// </summary>
internal sealed class JobsDashboardAccess : IDisposable
{
    public const string UserNameKey = "JobsDashboard:UserName";
    public const string PasswordKey = "JobsDashboard:Password";

    /// <summary>Public on purpose (README), like the test users: it opens only a local database with made-up data.</summary>
    public const string TestUserName = "operacao";

    /// <summary>Wrong passwords per minute from one address.</summary>
    public const int AttemptsPerMinute = AuthExtensions.LoginAttemptsPerMinute;

    private readonly byte[]? _userName;
    private readonly byte[]? _password;

    // Counts only the failures: an open dashboard asks for news every two seconds.
    private readonly PartitionedRateLimiter<string> _failures = PartitionedRateLimiter.Create<string, string>(address =>
        RateLimitPartition.GetFixedWindowLimiter(
            address,
            _ => new FixedWindowRateLimiterOptions { PermitLimit = AttemptsPerMinute, Window = TimeSpan.FromMinutes(1) }));

    private JobsDashboardAccess()
    {
    }

    private JobsDashboardAccess(string userName, string password)
    {
        _userName = Hash(userName);
        _password = Hash(password);
    }

    /// <summary>False outside Development without the configuration: then there is no dashboard, and nobody gets in.</summary>
    public bool IsEnabled => _userName is not null;

    /// <exception cref="InvalidOperationException">Only one of the two values is set, or one is not valid.</exception>
    public static JobsDashboardAccess Create(IConfiguration configuration, bool isDevelopment)
    {
        var userName = configuration[UserNameKey];
        var password = configuration[PasswordKey];
        if (string.IsNullOrWhiteSpace(userName) && string.IsNullOrWhiteSpace(password))
        {
            return isDevelopment ? new JobsDashboardAccess(TestUserName, InitialUsers.TestPassword) : new JobsDashboardAccess();
        }

        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException($"Set both '{UserNameKey}' and '{PasswordKey}', or none.");
        }

        if (userName.Contains(':', StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"'{UserNameKey}' cannot have a colon, which separates it from the password.");
        }

        if (password.Length < PasswordRules.MinLength)
        {
            throw new InvalidOperationException($"'{PasswordKey}' must have at least {PasswordRules.MinLength} characters.");
        }

        return new JobsDashboardAccess(userName, password);
    }

    /// <summary>Whether the address got the password wrong too many times in the last minute.</summary>
    public bool IsBlocked(string address)
    {
        using var lease = _failures.AttemptAcquire(address, permitCount: 0);
        return !lease.IsAcquired;
    }

    public bool Verify(string userName, string password, string address)
    {
        // Both, always, and in constant time, so the time does not tell which one is wrong.
        var isRight = CryptographicOperations.FixedTimeEquals(Hash(userName), _userName)
            & CryptographicOperations.FixedTimeEquals(Hash(password), _password);
        if (!isRight)
        {
            _failures.AttemptAcquire(address).Dispose();
        }

        return isRight;
    }

    public void Dispose() => _failures.Dispose();

    // Only to compare values of the same length. Nothing is stored, so it does not need to be slow.
    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
