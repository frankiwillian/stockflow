using StockFlow.Domain.Users;

namespace StockFlow.Application.Users;

public sealed record LoginRequest
{
    /// <summary>Upper and lower case are the same.</summary>
    /// <example>gestor</example>
    public required string UserName { get; init; }

    /// <example>StockFlow-demo-2026</example>
    public required string Password { get; init; }

    public LoginCommand ToCommand() => new(UserName, Password);
}

public sealed record RefreshSessionRequest
{
    /// <summary>The refresh token of the last answer. It works only once.</summary>
    public required string RefreshToken { get; init; }

    public RefreshSessionCommand ToCommand() => new(RefreshToken);
}

public sealed record TokenResponse
{
    /// <summary>Goes in the `Authorization: Bearer` header of every request.</summary>
    public required string AccessToken { get; init; }

    /// <example>Bearer</example>
    public string TokenType { get; init; } = "Bearer";

    /// <example>2026-12-02T09:15:00+00:00</example>
    public DateTimeOffset AccessTokenExpiresAt { get; init; }

    /// <summary>Trade it for new tokens in `/api/auth/refresh` before the access token expires.</summary>
    public required string RefreshToken { get; init; }

    /// <example>2026-12-09T09:00:00+00:00</example>
    public DateTimeOffset RefreshTokenExpiresAt { get; init; }

    /// <summary>The name that signs what this person does.</summary>
    /// <example>gestor</example>
    public required string UserName { get; init; }

    /// <summary>Operator, Buyer or Manager.</summary>
    /// <example>Manager</example>
    public UserRole Role { get; init; }

    internal static TokenResponse From(User user, UserSession session, RefreshToken refreshToken, AccessToken accessToken) => new()
    {
        AccessToken = accessToken.Value,
        AccessTokenExpiresAt = accessToken.ExpiresAt,
        RefreshToken = refreshToken.Value,
        RefreshTokenExpiresAt = session.ExpiresAt,
        UserName = user.UserName,
        Role = user.Role,
    };
}
