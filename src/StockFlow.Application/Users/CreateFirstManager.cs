using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Users;

namespace StockFlow.Application.Users;

/// <summary>Creates the manager who enters a new installation. Answers false, and changes nothing, when there is any user.</summary>
public sealed record CreateFirstManagerCommand(string UserName, string Password) : ICommand<bool>;

public sealed class CreateFirstManagerCommandValidator : AbstractValidator<CreateFirstManagerCommand>
{
    public CreateFirstManagerCommandValidator()
    {
        RuleFor(c => c.UserName).NotEmpty().MaximumLength(User.UserNameMaxLength);
        RuleFor(c => c.Password).NotEmpty().Length(PasswordRules.MinLength, PasswordRules.MaxLength);
    }
}

internal sealed class CreateFirstManagerHandler(
    IUserRepository users,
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

        users.Add(User.Create(request.UserName, UserRole.Manager, passwords.Hash(request.Password), clock.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
