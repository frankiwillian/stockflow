using StockFlow.Application.Common.Messaging;

namespace StockFlow.Application.Users;

/// <summary>Ends a session: its refresh token stops working. Doing it twice changes nothing.</summary>
public sealed record LogoutCommand(Guid SessionId) : ICommand;

internal sealed class LogoutHandler(IUserSessionRepository sessions, TimeProvider clock) : ICommandHandler<LogoutCommand>
{
    public async Task<Unit> HandleAsync(LogoutCommand request, CancellationToken cancellationToken)
    {
        // Not through the unit of work: a refresh at the same time could win, and the session would outlive the logout.
        await sessions.RevokeAsync(request.SessionId, clock.GetUtcNow(), cancellationToken);
        return Unit.Value;
    }
}
