using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Users;

namespace StockFlow.Application.Users;

/// <summary>Starts a session with the user name and the password.</summary>
public sealed record LoginCommand(string UserName, string Password) : ICommand<TokenResponse>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(c => c.UserName).NotEmpty().MaximumLength(User.UserNameMaxLength);
        RuleFor(c => c.Password).NotEmpty().MaximumLength(PasswordRules.MaxLength);
    }
}

internal sealed class LoginHandler(
    IUserRepository users,
    IUserSessionRepository sessions,
    IPasswordHasher passwords,
    IAccessTokenIssuer accessTokens,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<LoginCommand, TokenResponse>
{
    public async Task<TokenResponse> HandleAsync(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await users.GetByUserNameAsync(User.NormalizeUserName(request.UserName), cancellationToken);

        // Verified even without a user, and answered the same way, so nobody finds out which users exist.
        if (!passwords.Verify(user?.PasswordHash, request.Password) || user is null)
        {
            throw new AuthenticationFailedException("auth.invalid_credentials", "The user name or the password is wrong.");
        }

        var now = clock.GetUtcNow();
        await sessions.DeleteEndedAsync(user.Id, now, cancellationToken);

        var (session, refreshToken) = UserSession.Start(user.Id, now);
        sessions.Add(session);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return TokenResponse.From(user, session, refreshToken, accessTokens.Issue(user, session.Id));
    }
}
