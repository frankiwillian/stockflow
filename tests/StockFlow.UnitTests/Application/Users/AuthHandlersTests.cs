using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Users;
using StockFlow.Domain.Users;

namespace StockFlow.UnitTests.Application.Users;

public class AuthHandlersTests
{
    private const string Password = "a right password";
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    private readonly Mock<IUserRepository> users = new();
    private readonly Mock<IUserSessionRepository> sessions = new();
    private readonly Mock<IPasswordHasher> passwords = new();
    private readonly Mock<IAccessTokenIssuer> accessTokens = new();
    private readonly Mock<IUnitOfWork> unitOfWork = new();
    private readonly FixedTimeProvider clock = new(Now);
    private readonly User user = User.Create("comprador", UserRole.Buyer, "hash", Now.AddDays(-1));

    public AuthHandlersTests()
    {
        users.Setup(u => u.GetByUserNameAsync("comprador", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        users.Setup(u => u.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        passwords.Setup(p => p.Verify("hash", Password)).Returns(true);
        accessTokens.Setup(t => t.Issue(It.IsAny<User>(), It.IsAny<Guid>()))
            .Returns((User u, Guid session) => new AccessToken($"{u.UserName}/{session}", Now.AddMinutes(15)));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<TokenResponse> LoginAsync(string userName, string password) =>
        new LoginHandler(users.Object, sessions.Object, passwords.Object, accessTokens.Object, unitOfWork.Object, clock)
            .HandleAsync(new LoginCommand(userName, password), Ct);

    private Task<TokenResponse> RefreshAsync(string token) =>
        new RefreshSessionHandler(users.Object, sessions.Object, accessTokens.Object, unitOfWork.Object, clock)
            .HandleAsync(new RefreshSessionCommand(token), Ct);

    private Task<Unit> LogoutAsync(Guid sessionId) =>
        new LogoutHandler(sessions.Object, unitOfWork.Object, clock).HandleAsync(new LogoutCommand(sessionId), Ct);

    private (UserSession Session, RefreshToken Token) GivenSession(DateTimeOffset startedAt)
    {
        var (session, token) = UserSession.Start(user.Id, startedAt);
        sessions.Setup(s => s.GetByIdAsync(session.Id, It.IsAny<CancellationToken>())).ReturnsAsync(session);
        return (session, token);
    }

    private void ShouldHaveSaved(int times) =>
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(times));

    [Theory]
    [InlineData("comprador")]
    [InlineData(" Comprador ")]
    public async Task Login_ShouldStartASessionAndReturnBothTokens(string userName)
    {
        UserSession? started = null;
        sessions.Setup(s => s.Add(It.IsAny<UserSession>())).Callback((UserSession s) => started = s);

        var response = await LoginAsync(userName, Password);

        started.ShouldNotBeNull();
        started.UserId.ShouldBe(user.Id);
        RefreshToken.TryParse(response.RefreshToken, out var refreshToken).ShouldBeTrue();
        started.TokenHash.ShouldBe(refreshToken.ComputeHash());
        response.AccessToken.ShouldBe($"comprador/{started.Id}");
        response.AccessTokenExpiresAt.ShouldBe(Now.AddMinutes(15));
        response.RefreshTokenExpiresAt.ShouldBe(Now.AddDays(7));
        (response.TokenType, response.UserName, response.Role).ShouldBe(("Bearer", "comprador", UserRole.Buyer));
        ShouldHaveSaved(1);
    }

    [Fact]
    public async Task Login_ShouldDeleteTheEndedSessionsOfTheUser()
    {
        await LoginAsync("comprador", Password);

        sessions.Verify(s => s.DeleteEndedAsync(user.Id, Now, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Login_WithUnknownUserOrWrongPassword_ShouldFailTheSameWay()
    {
        var unknown = await Should.ThrowAsync<AuthenticationFailedException>(() => LoginAsync("ninguem", Password));
        var wrong = await Should.ThrowAsync<AuthenticationFailedException>(() => LoginAsync("comprador", "wrong"));

        unknown.Code.ShouldBe("auth.invalid_credentials");
        (unknown.Code, unknown.Message).ShouldBe((wrong.Code, wrong.Message));
        sessions.Verify(s => s.Add(It.IsAny<UserSession>()), Times.Never);
        ShouldHaveSaved(0);
    }

    [Fact]
    public async Task Login_WithUnknownUser_ShouldStillHashThePassword()
    {
        // Answering at once would tell which users exist.
        await Should.ThrowAsync<AuthenticationFailedException>(() => LoginAsync("ninguem", Password));

        passwords.Verify(p => p.Verify(null, Password), Times.Once);
    }

    [Fact]
    public async Task Refresh_ShouldRotateTheTokenAndUseTheCurrentUser()
    {
        var (session, token) = GivenSession(Now.AddDays(-6));

        var response = await RefreshAsync(token.Value);

        response.RefreshToken.ShouldNotBe(token.Value);
        response.AccessToken.ShouldBe($"comprador/{session.Id}");
        response.RefreshTokenExpiresAt.ShouldBe(Now.AddDays(7));
        ShouldHaveSaved(1);
    }

    [Fact]
    public async Task Refresh_WithAReplacedToken_ShouldSaveTheRevocation()
    {
        var (session, token) = GivenSession(Now.AddDays(-1));
        await RefreshAsync(token.Value);

        var exception = await Should.ThrowAsync<AuthenticationFailedException>(() => RefreshAsync(token.Value));

        exception.Code.ShouldBe("auth.invalid_refresh_token");
        session.RevokedAt.ShouldBe(Now);
        ShouldHaveSaved(2);
    }

    [Fact]
    public async Task Refresh_WithUnknownMalformedOrExpiredToken_ShouldFailTheSameWay()
    {
        var (_, expired) = GivenSession(Now.AddDays(-7));

        foreach (var token in new[] { "abc", RefreshToken.New(Guid.NewGuid()).Value, expired.Value })
        {
            (await Should.ThrowAsync<AuthenticationFailedException>(() => RefreshAsync(token)))
                .Code.ShouldBe("auth.invalid_refresh_token");
        }

        accessTokens.Verify(t => t.Issue(It.IsAny<User>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task Logout_ShouldRevokeTheSession()
    {
        var (session, _) = GivenSession(Now.AddDays(-1));

        await LogoutAsync(session.Id);

        session.RevokedAt.ShouldBe(Now);
        ShouldHaveSaved(1);
    }

    [Fact]
    public async Task Logout_OfASessionThatIsGone_ShouldDoNothing() => await Should.NotThrowAsync(() => LogoutAsync(Guid.NewGuid()));
}
