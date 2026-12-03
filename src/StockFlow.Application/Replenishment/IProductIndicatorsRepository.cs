using StockFlow.Domain.Replenishment;

namespace StockFlow.Application.Replenishment;

/// <summary>The numbers stored by the nightly recalculation.</summary>
public interface IProductIndicatorsRepository
{
    /// <summary>Indicators by product, read only. A product that was never calculated is left out.</summary>
    Task<IReadOnlyDictionary<Guid, ProductIndicators>> ListAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    /// <summary>Indicators of every product of the company, tracked for changes.</summary>
    Task<IReadOnlyDictionary<Guid, ProductIndicators>> ListForUpdateAsync(CancellationToken cancellationToken);

    void Add(ProductIndicators indicators);
}
