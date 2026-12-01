using FluentValidation;
using StockFlow.Domain.Stock;

namespace StockFlow.Application.Stock;

public sealed class RegisterMovementRequestValidator : AbstractValidator<RegisterMovementRequest>
{
    public RegisterMovementRequestValidator()
    {
        RuleFor(r => r.Type).NotNull().IsInEnum();

        RuleFor(r => r.Quantity)
            .GreaterThan(0)
            .When(r => r.Type is StockMovementType.Inbound or StockMovementType.Outbound)
            .WithMessage("'Quantity' must be greater than zero for inbound and outbound movements.");

        RuleFor(r => r.Quantity)
            .NotEqual(0)
            .When(r => r.Type is StockMovementType.Adjustment)
            .WithMessage("'Quantity' cannot be zero for adjustments.");

        RuleFor(r => r.Reason)
            .NotEmpty()
            .When(r => r.Type is StockMovementType.Adjustment)
            .WithMessage("'Reason' is required for adjustments.");

        RuleFor(r => r.Reason).MaximumLength(StockMovement.ReasonMaxLength);
        RuleFor(r => r.SourceDocument).MaximumLength(StockMovement.SourceDocumentMaxLength);
    }
}
