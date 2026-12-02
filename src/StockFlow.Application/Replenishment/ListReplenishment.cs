using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Replenishment;

namespace StockFlow.Application.Replenishment;

/// <summary>When and how much to buy of every product, the most urgent first.</summary>
public sealed record ListReplenishmentQuery(int Page, int PageSize) : IQuery<PagedResult<ReplenishmentResponse>>, IPagedRequest;

public sealed class ListReplenishmentQueryValidator : AbstractValidator<ListReplenishmentQuery>
{
    public ListReplenishmentQueryValidator() => Include(new PagingValidator());
}

internal sealed class ListReplenishmentHandler(
    IReplenishmentReader reader,
    ReplenishmentParameters parameters,
    TimeProvider clock)
    : IQueryHandler<ListReplenishmentQuery, PagedResult<ReplenishmentResponse>>
{
    public async Task<PagedResult<ReplenishmentResponse>> HandleAsync(
        ListReplenishmentQuery request,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        var products = await reader.ListProductsAsync(cancellationToken);
        var sales = await reader.ListSalesAsync(today.AddDays(-DailyDemand.WindowDays), today.AddDays(-1), cancellationToken);
        var salesByProduct = sales.ToDictionary(history => history.ProductId);

        // Paged here and not in the database: the order depends on the status, which is calculated.
        var page = request.ToPageRequest();
        var items = products
            .Select(stock => ToResponse(stock, salesByProduct.GetValueOrDefault(stock.Product.Id), today))
            .OrderBy(item => item.Status)
            .ThenBy(item => item.Sku, StringComparer.Ordinal)
            .Skip(page.Skip)
            .Take(page.PageSize);

        return new PagedResult<ReplenishmentResponse>([.. items], page.Page, page.PageSize, products.Count);
    }

    private ReplenishmentResponse ToResponse(ProductAvailability stock, ProductSalesHistory? history, DateOnly today)
    {
        var product = stock.Product;
        var demand = DailyDemand.Estimate(history?.Sales ?? [], history?.FirstSaleOn, today, product.ManualDailyDemand);
        var levels = ReplenishmentCalculator.Calculate(product, demand, parameters);

        return new ReplenishmentResponse
        {
            ProductId = product.Id,
            Sku = product.Sku.Value,
            Name = product.Name,
            Available = stock.Available,
            SafetyStock = levels.SafetyStock,
            ReorderPoint = levels.ReorderPoint,
            EconomicOrderQuantity = levels.EconomicOrderQuantity,
            Status = levels.StatusFor(stock.Available),
            DemandSource = demand.Source,
        };
    }
}
