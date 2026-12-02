using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Stock;

namespace StockFlow.Application.Stock;

/// <summary>Registers an inbound, outbound or adjustment movement on a product's stock.</summary>
public sealed record RegisterStockMovementCommand(
    Guid ProductId,
    StockMovementType? Type,
    int Quantity,
    string? Reason,
    string? SourceDocument) : ICommand<MovementRegisteredResponse>;

public sealed class RegisterStockMovementCommandValidator : AbstractValidator<RegisterStockMovementCommand>
{
    public RegisterStockMovementCommandValidator()
    {
        RuleFor(c => c.Type)
            .NotNull()
            .IsInEnum()
            .NotEqual(StockMovementType.Sale)
            .WithMessage("'Type' must be Inbound, Outbound or Adjustment. Sales leave stock by shipping a sales order.");

        RuleFor(c => c.Quantity)
            .GreaterThan(0)
            .When(c => c.Type is StockMovementType.Inbound or StockMovementType.Outbound)
            .WithMessage("'Quantity' must be greater than zero for inbound and outbound movements.");

        RuleFor(c => c.Quantity)
            .NotEqual(0)
            .When(c => c.Type is StockMovementType.Adjustment)
            .WithMessage("'Quantity' cannot be zero for adjustments.");

        RuleFor(c => c.Reason)
            .NotEmpty()
            .When(c => c.Type is StockMovementType.Adjustment)
            .WithMessage("'Reason' is required for adjustments.");

        RuleFor(c => c.Reason).MaximumLength(StockMovement.ReasonMaxLength);
        RuleFor(c => c.SourceDocument).MaximumLength(StockMovement.SourceDocumentMaxLength);
    }
}

internal sealed class RegisterStockMovementHandler(
    IStockRepository stock,
    IUnitOfWork unitOfWork,
    IEventOutbox outbox,
    ICurrentUser currentUser,
    TimeProvider clock) : ICommandHandler<RegisterStockMovementCommand, MovementRegisteredResponse>
{
    public async Task<MovementRegisteredResponse> HandleAsync(RegisterStockMovementCommand request, CancellationToken cancellationToken)
    {
        var item = await stock.GetRequiredByProductIdAsync(request.ProductId, cancellationToken);
        var user = currentUser.Name;
        var now = clock.GetUtcNow();
        var availableBefore = item.Available;

        var movement = request.Type switch
        {
            StockMovementType.Inbound => item.Receive(request.Quantity, user, now, request.Reason, request.SourceDocument),
            StockMovementType.Outbound => item.Issue(request.Quantity, user, now, request.Reason, request.SourceDocument),
            StockMovementType.Adjustment => item.Adjust(request.Quantity, user, now, request.Reason!, request.SourceDocument),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Type, "Unknown movement type."),
        };

        stock.AddMovement(movement);
        if (movement.Quantity > 0)
        {
            outbox.Add(new StockBecameAvailable(Guid.CreateVersion7(), now, [request.ProductId]));
        }

        if (movement.Quantity < 0 || movement.Type is StockMovementType.Inbound)
        {
            outbox.Add(new StockLevelChanged(
                Guid.CreateVersion7(), now, [new StockLevelChange(request.ProductId, availableBefore, item.Available)]));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new MovementRegisteredResponse(StockMovementResponse.From(movement), StockBalanceResponse.From(item));
    }
}
