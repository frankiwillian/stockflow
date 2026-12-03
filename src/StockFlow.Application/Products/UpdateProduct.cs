using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Caching;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Products;

namespace StockFlow.Application.Products;

/// <summary>
/// Replaces the editable fields of a product (PUT semantics): an omitted optional field goes back
/// to its default. The SKU never changes.
/// </summary>
public sealed record UpdateProductCommand(
    Guid Id,
    string Name,
    decimal UnitCost,
    int LeadTimeDays,
    decimal? ServiceLevel,
    int? PackMultiple,
    decimal? ManualDailyDemand) : ICommand<ProductResponse>, IInvalidatesCache
{
    public IReadOnlyCollection<string> InvalidatedCacheGroups => [CacheGroups.Catalog, CacheGroups.AbcReport];
}

public sealed class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(c => c.UnitCost).GreaterThan(0);
        RuleFor(c => c.LeadTimeDays).GreaterThanOrEqualTo(1);
        RuleFor(c => c.ServiceLevel).Must(ProductRules.BeSupportedServiceLevel).WithMessage(ProductRules.ServiceLevelMessage);
        RuleFor(c => c.PackMultiple).GreaterThanOrEqualTo(1);
        RuleFor(c => c.ManualDailyDemand).GreaterThanOrEqualTo(0);
    }
}

internal sealed class UpdateProductHandler(IProductRepository products, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateProductCommand, ProductResponse>
{
    public async Task<ProductResponse> HandleAsync(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await products.GetRequiredAsync(request.Id, cancellationToken);

        product.Update(
            request.Name,
            request.UnitCost,
            request.LeadTimeDays,
            ProductRules.ToServiceLevel(request.ServiceLevel),
            request.PackMultiple ?? 1,
            request.ManualDailyDemand);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductResponse.From(product);
    }
}
