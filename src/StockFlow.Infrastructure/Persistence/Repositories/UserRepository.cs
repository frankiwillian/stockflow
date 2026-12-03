using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Users;
using StockFlow.Domain.Users;

namespace StockFlow.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(StockFlowDbContext context) : IUserRepository
{
    public Task<User?> GetByUserNameAsync(string userName, CancellationToken cancellationToken) =>
        context.Users.SingleOrDefaultAsync(u => u.UserName == userName, cancellationToken);

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Users.SingleOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => context.Users.AnyAsync(cancellationToken);

    public void Add(User user) => context.Users.Add(user);
}
