using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Users;

namespace StockFlow.Application.Users;

/// <summary>Creates the users that do not exist yet and leaves the others as they are. Meant for the test users of Development.</summary>
public sealed record CreateMissingUsersCommand(IReadOnlyList<NewUser> Users) : ICommand;

public sealed record NewUser(string UserName, string Password, UserRole Role);

internal sealed class CreateMissingUsersHandler(
    IUserRepository users,
    IPasswordHasher passwords,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<CreateMissingUsersCommand>
{
    public async Task<Unit> HandleAsync(CreateMissingUsersCommand request, CancellationToken cancellationToken)
    {
        foreach (var user in request.Users)
        {
            if (await users.GetByUserNameAsync(User.NormalizeUserName(user.UserName), cancellationToken) is null)
            {
                users.Add(User.Create(user.UserName, user.Role, passwords.Hash(user.Password), clock.GetUtcNow()));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
