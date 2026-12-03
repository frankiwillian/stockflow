using System.Buffers;
using StockFlow.Domain.Common;
using StockFlow.Domain.Stock;

namespace StockFlow.Domain.Users;

/// <summary>A person who signs in. The user name signs what they do in the audit trail, so it never changes.</summary>
public sealed class User
{
    /// <summary>The same limit of the audit trail.</summary>
    public const int UserNameMaxLength = StockMovement.UserMaxLength;

    public const string UserNameFormat = "User name must have letters (a to z), digits, '.', '-', '_' or '@'.";

    private static readonly SearchValues<char> AllowedInUserName = SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789.-_@");

    // Names that already sign records with no person behind them: the Worker, and the Api before it had a login.
    private static readonly string[] ReservedUserNames = ["system", "anonymous"];

    private User(Guid id, Guid companyId, string userName, UserRole role, string passwordHash, DateTimeOffset createdAt)
    {
        Id = id;
        CompanyId = companyId;
        UserName = userName;
        Role = role;
        PasswordHash = passwordHash;
        CreatedAt = createdAt;
    }

    // Used by EF Core to materialize the entity; values are set through the backing fields.
    private User()
    {
        UserName = string.Empty;
        PasswordHash = string.Empty;
    }

    public Guid Id { get; }

    /// <summary>The only company whose data this person sees.</summary>
    public Guid CompanyId { get; }

    /// <summary>In lower case.</summary>
    public string UserName { get; }

    public UserRole Role { get; }

    public string PasswordHash { get; }

    public DateTimeOffset CreatedAt { get; }

    public static User Create(Guid companyId, string userName, UserRole role, string passwordHash, DateTimeOffset createdAt)
    {
        var normalized = NormalizeUserName(userName);
        if (normalized.Length is 0 or > UserNameMaxLength || normalized.AsSpan().ContainsAnyExcept(AllowedInUserName))
        {
            throw new DomainException(
                "user.invalid_user_name",
                $"{UserNameFormat} It is required and has at most {UserNameMaxLength} characters.");
        }

        if (ReservedUserNames.Contains(normalized))
        {
            throw new DomainException("user.reserved_user_name", $"The user name '{normalized}' is reserved.");
        }

        if (!Enum.IsDefined(role))
        {
            throw new DomainException("user.invalid_role", "Role must be Operator, Buyer or Manager.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        ArgumentOutOfRangeException.ThrowIfEqual(companyId, Guid.Empty);

        return new User(Guid.CreateVersion7(), companyId, normalized, role, passwordHash, createdAt);
    }

#pragma warning disable CA1308 // Lower case is how the name is stored and shown, not a step of a comparison.
    public static string NormalizeUserName(string? userName) => userName?.Trim().ToLowerInvariant() ?? string.Empty;
#pragma warning restore CA1308
}
