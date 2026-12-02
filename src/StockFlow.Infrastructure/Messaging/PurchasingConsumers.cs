using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Stock;

namespace StockFlow.Infrastructure.Messaging;

public static class PurchasingConsumers
{
    internal const string ReorderPointQueue = "replenishment.check-reorder-point";
    internal const string SuggestionQueue = "purchasing.create-suggestion";

    /// <summary>The consumers that notice when a product reached its reorder point and suggest buying it.</summary>
    public static IServiceCollection AddPurchasingConsumers(this IServiceCollection services) => services
        .AddEventConsumer<StockLevelChanged, CheckReorderPoint>(ReorderPointQueue)
        .AddEventConsumer<StockBelowReorderPoint, CreatePurchaseSuggestion>(SuggestionQueue);
}
