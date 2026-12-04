using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Products;
using StockFlow.Application.Stock;
using StockFlow.Domain.Sales;

namespace StockFlow.Application.Sales;

/// <summary>
/// Creates a sales order without a reservation: the Worker reserves the stock right after, when it
/// receives <see cref="SalesOrderCreated"/>.
/// </summary>
public sealed record CreateSalesOrderCommand(string CustomerName, IReadOnlyList<SalesOrderLine>? Items)
    : ICommand<SalesOrderResponse>;

// Request shape only: the domain still enforces every business rule.
public sealed class CreateSalesOrderCommandValidator : AbstractValidator<CreateSalesOrderCommand>
{
    public CreateSalesOrderCommandValidator()
    {
        RuleFor(c => c.CustomerName).NotEmpty().MaximumLength(SalesOrder.CustomerNameMaxLength);

        RuleFor(c => c.Items)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(items => items!.Count <= SalesOrder.MaxItems)
            .WithMessage($"'Items' must have at most {SalesOrder.MaxItems} lines.")
            .Must(HaveDistinctProducts)
            .WithMessage("Each product can appear only once in 'Items'.");

        RuleForEach(c => c.Items)
            .NotNull()
            .ChildRules(line =>
            {
                line.RuleFor(l => l.ProductId).NotEmpty();
                line.RuleFor(l => l.Quantity).GreaterThan(0);
            });
    }

    private static bool HaveDistinctProducts(IReadOnlyList<SalesOrderLine>? items)
    {
        var products = items!.Where(l => l is not null).Select(l => l.ProductId).ToList();
        return products.Distinct().Count() == products.Count;
    }
}

internal sealed class CreateSalesOrderHandler(
    ISalesOrderRepository orders,
    IStockRepository stock,
    IProductRepository products,
    IUnitOfWork unitOfWork,
    IEventOutbox outbox,
    ICurrentUser currentUser,
    TimeProvider clock) : ICommandHandler<CreateSalesOrderCommand, SalesOrderResponse>
{
    public async Task<SalesOrderResponse> HandleAsync(CreateSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var lines = (request.Items ?? []).Select(l => (l.ProductId, l.Quantity)).ToList();
        var stockItems = await stock.ListByProductIdsAsync([.. lines.Select(l => l.ProductId)], cancellationToken);

        // Every product gets its stock item on creation, so a missing item means an unknown product.
        var unknownProducts = lines.Select(l => l.ProductId).Except(stockItems.Select(s => s.ProductId)).ToList();
        if (unknownProducts.Count > 0)
        {
            throw ProductErrors.NotFound(unknownProducts[0]);
        }

        var now = clock.GetUtcNow();
        var number = await orders.NextNumberAsync(cancellationToken);

        var order = SalesOrder.Create(number, request.CustomerName, lines, currentUser.Name, now);

        var orderProducts = await products.ListForAsync(order, cancellationToken);

        orders.Add(order);
        outbox.Add(new SalesOrderCreated(Guid.CreateVersion7(), now, order.Id));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return SalesOrderResponse.From(order, orderProducts);
    }
}
