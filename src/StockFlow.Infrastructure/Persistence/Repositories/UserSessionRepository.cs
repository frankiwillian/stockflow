using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Users;
using StockFlow.Domain.Users;

namespace StockFlow.Infrastructure.Persistence.Repositories;

internal sealed class UserSessionRepository(StockFlowDbContext context) : IUserSessionRepository
{
    public Task<UserSession?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.UserSessions.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public void Add(UserSession session) => context.UserSessions.Add(session);

    public Task DeleteEndedAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.UserSessions
            .Where(s => s.UserId == userId && (s.ExpiresAt <= now || s.RevokedAt != null))
            .ExecuteDeleteAsync(cancellationToken);

    public Task RevokeAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.UserSessions
            .Where(s => s.Id == id && s.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.RevokedAt, now), cancellationToken);
}
