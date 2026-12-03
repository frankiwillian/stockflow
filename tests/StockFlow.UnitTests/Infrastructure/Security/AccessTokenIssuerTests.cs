using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure.Security;
using StockFlow.UnitTests.Application;

namespace StockFlow.UnitTests.Infrastructure.Security;

public class AccessTokenIssuerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid CompanyId = Guid.NewGuid();

    [Fact]
    public void Token_ShouldSayWhoItIsAndLastFifteenMinutes()
    {
        var key = JwtSigningKey.Create(new ConfigurationBuilder().Build(), isDevelopment: true);
        var user = User.Create(CompanyId, "comprador", UserRole.Buyer, "hash", Now);
        var sessionId = Guid.NewGuid();

        var token = new AccessTokenIssuer(key, new FixedTimeProvider(Now)).Issue(user, sessionId);

        token.ExpiresAt.ShouldBe(Now.AddMinutes(15));
        var jwt = new JsonWebToken(token.Value);
        jwt.Alg.ShouldBe("HS256");
        jwt.Issuer.ShouldBe(JwtNames.Issuer);
        jwt.Audiences.ShouldBe([JwtNames.Audience]);
        jwt.ValidTo.ShouldBe(Now.AddMinutes(15).UtcDateTime);
        jwt.Subject.ShouldBe(user.Id.ToString());
        jwt.GetClaim(AccessTokenClaims.CompanyId).Value.ShouldBe(CompanyId.ToString());
        jwt.GetClaim(AccessTokenClaims.UserName).Value.ShouldBe("comprador");
        jwt.GetClaim(AccessTokenClaims.Role).Value.ShouldBe("Buyer");
        jwt.GetClaim(AccessTokenClaims.SessionId).Value.ShouldBe(sessionId.ToString());
    }
}
