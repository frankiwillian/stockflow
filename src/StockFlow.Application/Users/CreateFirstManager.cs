using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Companies;
using StockFlow.Domain.Users;

namespace StockFlow.Application.Users;

/// <summary>
/// Creates the manager who enters a new installation, and the company they work for. Answers false, and changes
/// nothing, when there is any user.
/// </summary>
public sealed record CreateFirstManagerCommand(string Company, string UserName, string Password) : ICommand<bool>;

public sealed class CreateFirstManagerCommandValidator : AbstractValidator<CreateFirstManagerCommand>
{
    public CreateFirstManagerCommandValidator()
    {
        RuleFor(c => c.Company).NotEmpty().MaximumLength(Company.NameMaxLength);
        RuleFor(c => c.UserName).NotEmpty().MaximumLength(User.UserNameMaxLength);
        RuleFor(c => c.Password).NotEmpty().Length(PasswordRules.MinLength, PasswordRules.MaxLength);
    }
}

internal sealed class CreateFirstManagerHandler(
    IUserRepository users,
    ICompanyRepository companies,
    IPasswordHasher passwords,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<CreateFirstManagerCommand, bool>
{
    public async Task<bool> HandleAsync(CreateFirstManagerCommand request, CancellationToken cancellationToken)
    {
        if (await users.AnyAsync(cancellationToken))
        {
            return false;
        }

        // It may exist: the migration to more than one company gives an owner to the data from before.
        var now = clock.GetUtcNow();
        var company = await companies.GetOrAddAsync(request.Company, now, cancellationToken);
        users.Add(User.Create(company.Id, request.UserName, UserRole.Manager, passwords.Hash(request.Password), now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
