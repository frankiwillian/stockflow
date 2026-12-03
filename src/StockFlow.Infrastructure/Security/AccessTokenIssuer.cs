using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StockFlow.Application.Users;
using StockFlow.Domain.Users;

namespace StockFlow.Infrastructure.Security;

/// <summary>Who issues the access tokens and for whom. Both are this Api.</summary>
public static class JwtNames
{
    public const string Issuer = "stockflow";
    public const string Audience = "stockflow-api";
}

/// <summary>Names of the claims inside the access token.</summary>
public static class AccessTokenClaims
{
    public const string UserId = JwtRegisteredClaimNames.Sub;
    public const string UserName = JwtRegisteredClaimNames.Name;
    public const string Role = "role";
    public const string SessionId = JwtRegisteredClaimNames.Sid;
    public const string CompanyId = "company";
}

/// <summary>
/// Signed JWT, valid for 15 minutes. Nothing is checked in the database while it lasts, so a logout or a change
/// of role takes up to that long to reach it.
/// </summary>
internal sealed class AccessTokenIssuer(JwtSigningKey key, TimeProvider clock) : IAccessTokenIssuer
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken Issue(User user, Guid sessionId)
    {
        // The token has no fractions of a second, so the date in the answer does not either.
        var now = DateTimeOffset.FromUnixTimeSeconds(clock.GetUtcNow().ToUnixTimeSeconds());
        var expiresAt = now + Lifetime;

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtNames.Issuer,
            Audience = JwtNames.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [AccessTokenClaims.UserId] = user.Id.ToString(),
                [AccessTokenClaims.CompanyId] = user.CompanyId.ToString(),
                [AccessTokenClaims.UserName] = user.UserName,
                [AccessTokenClaims.Role] = user.Role.ToString(),
                [AccessTokenClaims.SessionId] = sessionId.ToString(),
            },
            SigningCredentials = new SigningCredentials(key.SecurityKey, SecurityAlgorithms.HmacSha256),
        });

        return new AccessToken(token, expiresAt);
    }
}
