using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Caching;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Stock;
using StockFlow.Domain.Products;
using StockFlow.Domain.Stock;

namespace StockFlow.Application.Products;

/// <summary>Creates a product and its stock item (zero balance) in one save.</summary>
public sealed record CreateProductCommand(
    string Sku,
    string Name,
    decimal UnitCost,
    int LeadTimeDays,
    decimal? ServiceLevel,
    int? PackMultiple,
    decimal? ManualDailyDemand) : ICommand<ProductResponse>, IInvalidatesCache
{
    public IReadOnlyCollection<string> InvalidatedCacheGroups => [CacheGroups.Catalog, CacheGroups.AbcReport];
}

// Request shape only: the domain still enforces every business rule (and the SKU format).
public sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(c => c.Sku)
            .NotEmpty()
            .Must(sku => Domain.Products.Sku.TryCreate(sku, out _))
            .WithMessage(Domain.Products.Sku.FormatDescription);
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(c => c.UnitCost).GreaterThan(0);
        RuleFor(c => c.LeadTimeDays).GreaterThanOrEqualTo(1);
        RuleFor(c => c.ServiceLevel).Must(ProductRules.BeSupportedServiceLevel).WithMessage(ProductRules.ServiceLevelMessage);
        RuleFor(c => c.PackMultiple).GreaterThanOrEqualTo(1);
        RuleFor(c => c.ManualDailyDemand).GreaterThanOrEqualTo(0);
    }
}

internal sealed class CreateProductHandler(IProductRepository products, IStockRepository stock, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateProductCommand, ProductResponse>
{
    public async Task<ProductResponse> HandleAsync(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var sku = Sku.Create(request.Sku);
        if (await products.SkuExistsAsync(sku, cancellationToken))
        {
            throw ProductErrors.DuplicateSku(sku);
        }

        var product = Product.Create(
            sku,
            request.Name,
            request.UnitCost,
            request.LeadTimeDays,
            ProductRules.ToServiceLevel(request.ServiceLevel),
            request.PackMultiple ?? 1,
            request.ManualDailyDemand);

        products.Add(product);
        stock.Add(StockItem.Create(product.Id));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductResponse.From(product);
    }
}
