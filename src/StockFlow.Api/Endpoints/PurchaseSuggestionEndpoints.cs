using StockFlow.Api.Auth;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Purchasing;
using StockFlow.Domain.Purchasing;

namespace StockFlow.Api.Endpoints;

// Validation runs in the Application pipeline (ValidationBehavior); ProducesValidationProblem documents its 400.
internal static class PurchaseSuggestionEndpoints
{
    private const string DecisionNote =
        "A decision is final: changing it answers 422 `purchase_suggestion.already_decided`. " +
        "When two people decide at once, the second gets 409.";

    public static IEndpointRouteBuilder MapPurchaseSuggestionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/purchase-suggestions").WithTags("Purchase suggestions");

        group.MapGet("/", ListAsync)
            .WithName("ListPurchaseSuggestions")
            .RequirePolicy(Policies.Purchase)
            .WithSummary("Lists the purchase suggestions, newest first.")
            .WithDescription(
                "The Worker makes one when the available balance of a product reaches the reorder point, or when goods arrive and " +
                "are not enough to leave it. Every night, a job makes the ones that no stock movement asked for. The quantity is the economic order quantity. A product has at most one `Open` suggestion. " +
                "Without demand there is nothing to suggest: see `demandSource` in `/api/replenishment`. " +
                "Filter with `status`: `Open`, `Approved` or `Rejected`.")
            .ProducesValidationProblem();

        group.MapPost("/{id:guid}/approve", ApproveAsync)
            .WithName("ApprovePurchaseSuggestion")
            .RequirePolicy(Policies.Purchase)
            .WithSummary("Approves a suggestion.")
            .WithDescription(
                "It records who decided and when. The stock does not change: register an inbound movement when the goods arrive. " +
                "Approving an approved suggestion changes nothing. " + DecisionNote)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/reject", RejectAsync)
            .WithName("RejectPurchaseSuggestion")
            .RequirePolicy(Policies.Purchase)
            .WithSummary("Rejects a suggestion.")
            .WithDescription(
                "It records who decided and when. Selling more of the product while it is below the reorder point does not suggest it again. " +
                "Rejecting a rejected suggestion changes nothing. " + DecisionNote)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    private static Task<PagedResult<PurchaseSuggestionResponse>> ListAsync(
        PurchaseSuggestionStatus? status,
        [AsParameters] PageRequest page,
        ISender sender,
        CancellationToken cancellationToken) =>
        sender.SendAsync(new ListPurchaseSuggestionsQuery(status, page.Page, page.PageSize), cancellationToken);

    private static Task<PurchaseSuggestionResponse> ApproveAsync(Guid id, ISender sender, CancellationToken cancellationToken) =>
        sender.SendAsync(new ApprovePurchaseSuggestionCommand(id), cancellationToken);

    private static Task<PurchaseSuggestionResponse> RejectAsync(Guid id, ISender sender, CancellationToken cancellationToken) =>
        sender.SendAsync(new RejectPurchaseSuggestionCommand(id), cancellationToken);
}
