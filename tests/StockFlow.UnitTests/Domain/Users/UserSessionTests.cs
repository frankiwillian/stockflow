using StockFlow.Domain.Users;

namespace StockFlow.UnitTests.Domain.Users;

public class UserSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.CreateVersion7();

    private static (UserSession Session, RefreshToken Token) Start() => UserSession.Start(UserId, Now);

    [Fact]
    public void Start_ShouldLastSevenDaysAndKeepOnlyTheHash()
    {
        var (session, token) = Start();

        session.UserId.ShouldBe(UserId);
        session.ExpiresAt.ShouldBe(Now.AddDays(7));
        session.RevokedAt.ShouldBeNull();
        token.SessionId.ShouldBe(session.Id);
        session.TokenHash.ShouldBe(token.ComputeHash());
        session.TokenHash.Length.ShouldBe(RefreshToken.HashLength);
    }

    [Fact]
    public void Rotate_ShouldReplaceTheTokenAndRenewTheSession()
    {
        var (session, first) = Start();

        var second = session.Rotate(first, Now.AddDays(6));

        second.ShouldNotBeNull();
        second.ShouldNotBe(first);
        second.SessionId.ShouldBe(session.Id);
        session.TokenHash.ShouldBe(second.ComputeHash());
        session.ExpiresAt.ShouldBe(Now.AddDays(13));
    }

    [Fact]
    public void Rotate_WithATokenAlreadyReplaced_ShouldRevokeTheSession()
    {
        var (session, first) = Start();
        var second = session.Rotate(first, Now.AddHours(1))!;

        session.Rotate(first, Now.AddHours(2)).ShouldBeNull();

        session.RevokedAt.ShouldBe(Now.AddHours(2));
        // Whoever holds the newest token loses it too: there is no telling who the thief is.
        session.Rotate(second, Now.AddHours(3)).ShouldBeNull();
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void Rotate_ShouldStopAtTheExpiration(int secondsFromExpiration, bool works)
    {
        var (session, token) = Start();

        var next = session.Rotate(token, session.ExpiresAt.AddSeconds(secondsFromExpiration));

        (next is not null).ShouldBe(works);
        session.RevokedAt.ShouldBeNull();
    }

    [Fact]
    public void Rotate_WithTheTokenOfAnotherSession_ShouldThrow()
    {
        var (session, _) = Start();
        var (_, other) = Start();

        Should.Throw<ArgumentException>(() => session.Rotate(other, Now));
    }

    [Fact]
    public void Revoke_ShouldBlockTheTokenAndKeepTheFirstDate()
    {
        var (session, token) = Start();

        session.Revoke(Now.AddHours(1));
        session.Revoke(Now.AddHours(2));

        session.RevokedAt.ShouldBe(Now.AddHours(1));
        session.Rotate(token, Now.AddHours(3)).ShouldBeNull();
    }
}
