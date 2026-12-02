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
        var products = await reader.CalculateAsync(productIds: null, parameters, clock, cancellationToken);

        // Paged here and not in the database: the order depends on the status, which is calculated.
        var page = request.ToPageRequest();
        var items = products
            .Select(ToResponse)
            .OrderBy(item => item.Status)
            .ThenBy(item => item.Sku, StringComparer.Ordinal)
            .Skip(page.Skip)
            .Take(page.PageSize);

        return new PagedResult<ReplenishmentResponse>([.. items], page.Page, page.PageSize, products.Count);
    }

    private static ReplenishmentResponse ToResponse(ProductReplenishment item) => new()
    {
        ProductId = item.Product.Id,
        Sku = item.Product.Sku.Value,
        Name = item.Product.Name,
        Available = item.Available,
        SafetyStock = item.Levels.SafetyStock,
        ReorderPoint = item.Levels.ReorderPoint,
        EconomicOrderQuantity = item.Levels.EconomicOrderQuantity,
        Status = item.Levels.StatusFor(item.Available),
        DemandSource = item.DemandSource,
    };
}
