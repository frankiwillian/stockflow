using FluentValidation;
using StockFlow.Domain.Products;

namespace StockFlow.Application.Products;

// Request shape only: the domain still enforces every business rule (and the SKU format).
public sealed class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(r => r.Sku)
            .NotEmpty()
            .Must(sku => Sku.TryCreate(sku, out _))
            .WithMessage(Sku.FormatDescription);
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(r => r.UnitCost).GreaterThan(0);
        RuleFor(r => r.LeadTimeDays).GreaterThanOrEqualTo(1);
        RuleFor(r => r.ServiceLevel).Must(ProductRules.BeSupportedServiceLevel).WithMessage(ProductRules.ServiceLevelMessage);
        RuleFor(r => r.PackMultiple).GreaterThanOrEqualTo(1);
        RuleFor(r => r.ManualDailyDemand).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdateProductRequestValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(r => r.UnitCost).GreaterThan(0);
        RuleFor(r => r.LeadTimeDays).GreaterThanOrEqualTo(1);
        RuleFor(r => r.ServiceLevel).Must(ProductRules.BeSupportedServiceLevel).WithMessage(ProductRules.ServiceLevelMessage);
        RuleFor(r => r.PackMultiple).GreaterThanOrEqualTo(1);
        RuleFor(r => r.ManualDailyDemand).GreaterThanOrEqualTo(0);
    }
}

internal static class ProductRules
{
    public const string ServiceLevelMessage = "'Service Level' must be 90, 95, 97.5 or 99.";

    private static readonly decimal[] SupportedServiceLevels = [90m, 95m, 97.5m, 99m];

    public static bool BeSupportedServiceLevel(decimal? serviceLevel) =>
        serviceLevel is not { } value || SupportedServiceLevels.Contains(value);
}
