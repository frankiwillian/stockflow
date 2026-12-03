using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;

namespace StockFlow.Application.Users;

/// <summary>Ends a session: its refresh token stops working. Doing it twice changes nothing.</summary>
public sealed record LogoutCommand(Guid SessionId) : ICommand;

internal sealed class LogoutHandler(IUserSessionRepository sessions, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<LogoutCommand>
{
    public async Task<Unit> HandleAsync(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (await sessions.GetByIdAsync(request.SessionId, cancellationToken) is { } session)
        {
            session.Revoke(clock.GetUtcNow());
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}
