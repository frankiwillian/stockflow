using StockFlow.Domain.Companies;
using StockFlow.Domain.Users;

namespace StockFlow.Application.Users;

public interface IUserRepository
{
    /// <param name="userName">Already normalized by <see cref="User.NormalizeUserName"/>.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<User?> GetByUserNameAsync(string userName, CancellationToken cancellationToken);

    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> AnyAsync(CancellationToken cancellationToken);

    void Add(User user);
}

public interface ICompanyRepository
{
    /// <param name="name">Already normalized by <see cref="Company.NormalizeName"/>.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<Company?> GetByNameAsync(string name, CancellationToken cancellationToken);

    /// <summary>Ids of every company, for work that goes through all of them.</summary>
    Task<IReadOnlyList<Guid>> ListIdsAsync(CancellationToken cancellationToken);

    void Add(Company company);
}

public interface IUserSessionRepository
{
    /// <summary>The session, tracked for changes.</summary>
    Task<UserSession?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    void Add(UserSession session);

    /// <summary>Deletes at once, outside the unit of work, the sessions of the user that expired or were revoked.</summary>
    Task DeleteEndedAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// Ends the session at once, outside the unit of work and whatever version it is in. A refresh that read it
    /// before fails to save. A session that ended or does not exist stays as it is.
    /// </summary>
    Task RevokeAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>Slow, salted hash for passwords.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>False with a null hash (no such user), after the same work, so the time does not tell which users exist.</summary>
    bool Verify(string? hash, string password);
}

/// <summary>Issues the short-lived token that goes with every request.</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(User user, Guid sessionId);
}

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);
