using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Users;

namespace StockFlow.Application.Users;

/// <summary>Trades a refresh token for new tokens. Using a token that was already traded ends the session.</summary>
public sealed record RefreshSessionCommand(string RefreshToken) : ICommand<TokenResponse>;

public sealed class RefreshSessionCommandValidator : AbstractValidator<RefreshSessionCommand>
{
    public RefreshSessionCommandValidator() => RuleFor(c => c.RefreshToken).NotEmpty();
}

internal sealed class RefreshSessionHandler(
    IUserRepository users,
    IUserSessionRepository sessions,
    IAccessTokenIssuer accessTokens,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<RefreshSessionCommand, TokenResponse>
{
    public async Task<TokenResponse> HandleAsync(RefreshSessionCommand request, CancellationToken cancellationToken)
    {
        if (!RefreshToken.TryParse(request.RefreshToken, out var current)
            || await sessions.GetByIdAsync(current.SessionId, cancellationToken) is not { } session)
        {
            throw InvalidToken();
        }

        var next = session.Rotate(current, clock.GetUtcNow());

        // Saved in both cases: a refused token may have revoked the session.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // The user is read again, so a change of role takes effect here.
        if (next is null || await users.GetByIdAsync(session.UserId, cancellationToken) is not { } user)
        {
            throw InvalidToken();
        }

        return TokenResponse.From(user, session, next, accessTokens.Issue(user, session.Id));
    }

    private static AuthenticationFailedException InvalidToken() =>
        new("auth.invalid_refresh_token", "The refresh token is not valid anymore. Log in again.");
}
