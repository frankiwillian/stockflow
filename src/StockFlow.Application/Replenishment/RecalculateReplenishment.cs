using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Reports;
using StockFlow.Domain.Abc;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Replenishment;

namespace StockFlow.Application.Replenishment;

/// <summary>
/// Stores the numbers of every product of the company and suggests the purchases that no stock movement asked for:
/// a reorder point that rose past the balance, or a product that never moved. Running it again changes nothing but
/// the numbers that really changed.
/// </summary>
public sealed record RecalculateReplenishmentCommand : ICommand<RecalculationResult>;

public sealed record RecalculationResult(int ProductsCalculated, int SuggestionsCreated);

internal sealed class RecalculateReplenishmentHandler(
    IReplenishmentReader reader,
    IAbcReportReader abcReader,
    IProductIndicatorsRepository indicators,
    IPurchaseSuggestionRepository suggestions,
    IUnitOfWork unitOfWork,
    ReplenishmentParameters parameters,
    TimeProvider clock) : ICommandHandler<RecalculateReplenishmentCommand, RecalculationResult>
{
    public async Task<RecalculationResult> HandleAsync(RecalculateReplenishmentCommand request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        // Before the balances. In the other order, goods that arrive in between would end the hold of the last decision
        // without being in the balance, and the job would suggest what has just arrived.
        var histories = await suggestions.ListHistoryAsync(cancellationToken);

        var products = await reader.CalculateAsync(productIds: null, parameters, clock, cancellationToken);
        var curve = await abcReader.ClassifyAsync(clock, cancellationToken);
        var stored = await indicators.ListForUpdateAsync(cancellationToken);

        var classes = curve.Items.ToDictionary(item => item.Consumption.ProductId, item => item.Class);
        var created = 0;

        foreach (var product in products)
        {
            var productId = product.Product.Id;

            // A product created between the two queries is not in the curve. It has no sales, so it is C.
            var abcClass = classes.GetValueOrDefault(productId, AbcClass.C);
            if (stored.TryGetValue(productId, out var current))
            {
                current.Update(product.Demand, product.Levels, abcClass, now);
            }
            else
            {
                indicators.Add(ProductIndicators.Create(productId, product.Demand, product.Levels, abcClass, now));
            }

            if (product.Levels.CallForPurchase(product.Available)
                && histories.GetValueOrDefault(productId, PurchaseHistory.None).AllowsSuggestion)
            {
                suggestions.Add(PurchaseSuggestion.Create(
                    productId,
                    product.Levels.EconomicOrderQuantity,
                    product.Available,
                    product.Levels.ReorderPoint,
                    now));
                created++;
            }
        }

        // One save for the whole company. If a sale suggests the same purchase meanwhile, it fails with a conflict
        // and the next attempt finds that suggestion.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new RecalculationResult(products.Count, created);
    }
}
