using StockFlow.Domain.Replenishment;

namespace StockFlow.Application.Replenishment;

/// <summary>The numbers stored by the nightly recalculation.</summary>
public interface IProductIndicatorsRepository
{
    /// <summary>Indicators by product, tracked for changes. A product that was never calculated is left out.</summary>
    /// <param name="productIds">Products to read, or null for all of them.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyDictionary<Guid, ProductIndicators>> ListAsync(
        IReadOnlyCollection<Guid>? productIds,
        CancellationToken cancellationToken);

    void Add(ProductIndicators indicators);
}
