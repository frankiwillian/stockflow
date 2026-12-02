using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Abc;
using StockFlow.Domain.Products;

namespace StockFlow.Application.Reports;

/// <summary>ABC curve of the last 12 months, today included.</summary>
public sealed record GetAbcReportQuery(int Page, int PageSize) : IQuery<AbcReportResponse>, IPagedRequest
{
    public const int PeriodMonths = 12;
}

public sealed class GetAbcReportQueryValidator : AbstractValidator<GetAbcReportQuery>
{
    public GetAbcReportQueryValidator() => Include(new PagingValidator());
}

internal sealed class GetAbcReportHandler(IAbcReportReader reader, TimeProvider clock)
    : IQueryHandler<GetAbcReportQuery, AbcReportResponse>
{
    private const int PercentageDecimalPlaces = 2;

    public async Task<AbcReportResponse> HandleAsync(GetAbcReportQuery request, CancellationToken cancellationToken)
    {
        // Today counts, unlike in the daily demand: this is a sum, so a day that is not over distorts nothing.
        var to = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var from = to.AddMonths(-GetAbcReportQuery.PeriodMonths).AddDays(1);

        var sales = await reader.ListSalesAsync(from, to, cancellationToken);
        var curve = AbcClassifier.Classify(
            [.. sales.Select(product => new ProductConsumption(product.ProductId, Sku.Create(product.Sku), product.ConsumptionValue))]);

        return new AbcReportResponse
        {
            From = from,
            To = to,
            ConsumptionValue = curve.Sum(item => item.Consumption.Value),
            Classes = [.. Enum.GetValues<AbcClass>().Select(abcClass => Summarize(abcClass, curve))],
            Products = GetPage(request.ToPageRequest(), curve, sales),
        };
    }

    private static AbcClassSummary Summarize(AbcClass abcClass, IReadOnlyList<AbcClassification> curve)
    {
        var items = curve.Where(item => item.Class == abcClass).ToList();

        return new AbcClassSummary
        {
            Class = abcClass,
            ProductCount = items.Count,
            ConsumptionValue = items.Sum(item => item.Consumption.Value),
            Percentage = Round(items.Sum(item => item.Percentage)),
        };
    }

    // Paged here and not in the database: the percentages accumulate over every product.
    private static PagedResult<AbcProductResponse> GetPage(
        PageRequest page,
        IReadOnlyList<AbcClassification> curve,
        IReadOnlyList<ProductSales> sales)
    {
        var salesByProduct = sales.ToDictionary(product => product.ProductId);
        var items = curve
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(item => ToResponse(item, salesByProduct[item.Consumption.ProductId]));

        return new PagedResult<AbcProductResponse>([.. items], page.Page, page.PageSize, curve.Count);
    }

    private static AbcProductResponse ToResponse(AbcClassification item, ProductSales sales) => new()
    {
        ProductId = sales.ProductId,
        Sku = sales.Sku,
        Name = sales.Name,
        QuantitySold = sales.QuantitySold,
        UnitCost = sales.UnitCost,
        ConsumptionValue = sales.ConsumptionValue,
        Percentage = Round(item.Percentage),
        CumulativePercentage = Round(item.CumulativePercentage),
        Class = item.Class,
    };

    private static decimal Round(decimal percentage) =>
        decimal.Round(percentage, PercentageDecimalPlaces, MidpointRounding.AwayFromZero);
}
