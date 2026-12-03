using System.Security.Cryptography;

namespace StockFlow.Domain.Users;

/// <summary>
/// One login of a user, kept alive by a refresh token that changes on every use. A token that was already
/// replaced means that two people hold it, and there is no telling which one is the owner: the session ends
/// and both need the password again.
/// </summary>
public sealed class UserSession
{
    /// <summary>How long a session lasts without being renewed.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private UserSession(Guid id, Guid userId, DateTimeOffset createdAt)
    {
        Id = id;
        UserId = userId;
        CreatedAt = createdAt;
        TokenHash = [];
    }

    // Used by EF Core to materialize the entity; values are set through the backing fields.
    private UserSession() => TokenHash = [];

    public Guid Id { get; }

    public Guid UserId { get; }

    /// <summary>Hash of the only refresh token that works.</summary>
#pragma warning disable CA1819 // EF Core maps a binary column to an array.
    public byte[] TokenHash { get; private set; }
#pragma warning restore CA1819

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>When it ended before expiring, by logout or by the reuse of a token.</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    public static (UserSession Session, RefreshToken Token) Start(Guid userId, DateTimeOffset now)
    {
        // Random, and not the sequential id of the other entities: whoever knows it can end the session.
        var session = new UserSession(Guid.NewGuid(), userId, now);
        return (session, session.IssueToken(now));
    }

    /// <summary>Trades the token for a new one. Null when the session ended, which a replaced token causes on the spot.</summary>
    public RefreshToken? Rotate(RefreshToken token, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(token);
        if (token.SessionId != Id)
        {
            throw new ArgumentException("The refresh token belongs to another session.", nameof(token));
        }

        if (RevokedAt is not null || now >= ExpiresAt)
        {
            return null;
        }

        if (!CryptographicOperations.FixedTimeEquals(token.ComputeHash(), TokenHash))
        {
            Revoke(now);
            return null;
        }

        return IssueToken(now);
    }

    /// <summary>Ends the session. Ending it twice changes nothing.</summary>
    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;

    private RefreshToken IssueToken(DateTimeOffset now)
    {
        var token = RefreshToken.New(Id);
        TokenHash = token.ComputeHash();
        ExpiresAt = now + Lifetime;
        return token;
    }
}
