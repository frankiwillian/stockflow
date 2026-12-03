using StockFlow.Api.Auth;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Replenishment;

namespace StockFlow.Api.Endpoints;

// Validation runs in the Application pipeline (ValidationBehavior); ProducesValidationProblem documents its 400.
internal static class ReplenishmentEndpoints
{
    public static IEndpointRouteBuilder MapReplenishmentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/replenishment").WithTags("Replenishment");

        group.MapGet("/", ListAsync)
            .WithName("ListReplenishment")
            .RequirePolicy(Policies.Purchase)
            .WithSummary("Lists when and how much to buy of each product, the most urgent first.")
            .WithDescription(
                "`Stockout`: nothing available. `Attention`: available at or below the reorder point, so it is time to buy " +
                "the economic order quantity. `Ok`: available above the reorder point. Products with the same status are ordered by SKU. " +
                "The demand comes from the sales of the last 90 days, until yesterday; with less than 30 days since the first sale, " +
                "it is the manual demand of the product (`demandSource`). " +
                "A product that sold nothing in the 90 days has zero levels, even if the reason was a stockout: " +
                "a `Stockout` with a zero economic order quantity needs someone to decide how much to buy. " +
                "`abcClass` is the one thing here that is not calculated now: it comes from the last nightly recalculation (`abcCalculatedAt`).")
            .ProducesValidationProblem();

        return app;
    }

    private static Task<PagedResult<ReplenishmentResponse>> ListAsync(
        [AsParameters] PageRequest page,
        ISender sender,
        CancellationToken cancellationToken) =>
        sender.SendAsync(new ListReplenishmentQuery(page.Page, page.PageSize), cancellationToken);
}
