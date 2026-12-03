using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Users;

namespace StockFlow.Application.Users;

/// <summary>
/// Creates the users that do not exist yet, and their companies, and leaves the others as they are. Meant for the
/// test users of Development.
/// </summary>
public sealed record CreateMissingUsersCommand(IReadOnlyList<NewUser> Users) : ICommand;

public sealed record NewUser(string Company, string UserName, string Password, UserRole Role);

internal sealed class CreateMissingUsersHandler(
    IUserRepository users,
    ICompanyRepository companies,
    IPasswordHasher passwords,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<CreateMissingUsersCommand>
{
    public async Task<Unit> HandleAsync(CreateMissingUsersCommand request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        foreach (var group in request.Users.GroupBy(user => user.Company))
        {
            var missing = new List<NewUser>();
            foreach (var user in group)
            {
                if (await users.GetByUserNameAsync(User.NormalizeUserName(user.UserName), cancellationToken) is null)
                {
                    missing.Add(user);
                }
            }

            if (missing.Count == 0)
            {
                continue;
            }

            var company = await companies.GetOrAddAsync(group.Key, now, cancellationToken);
            foreach (var user in missing)
            {
                users.Add(User.Create(company.Id, user.UserName, user.Role, passwords.Hash(user.Password), now));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
