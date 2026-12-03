using Microsoft.AspNetCore.Http.HttpResults;
using StockFlow.Api.Auth;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Stock;

namespace StockFlow.Api.Endpoints;

// Validation runs in the Application pipeline (ValidationBehavior); ProducesValidationProblem documents its 400.
internal static class StockEndpoints
{
    public static IEndpointRouteBuilder MapStockEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products/{productId:guid}/stock").WithTags("Stock");

        group.MapGet("/", GetBalanceAsync)
            .WithName("GetStockBalance")
            .RequirePolicy(Policies.Read)
            .WithSummary("Gets the on-hand, reserved and available quantities of a product.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/movements", RegisterMovementAsync)
            .WithName("RegisterStockMovement")
            .RequirePolicy(Policies.MoveStock)
            .WithSummary("Registers an inbound, outbound or adjustment movement.")
            .WithDescription(
                "Outbound and negative adjustments can only take the available balance, since reserved stock belongs " +
                "to sales orders (422 `stock.insufficient_stock`). `Sale` is not accepted: sales leave stock by shipping a sales order. " +
                "When another request or the Worker changes the same balance at once, the answer is 409 `stock.concurrency_conflict`: try again. " +
                "The Location header points to the movement history.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/movements", GetHistoryAsync)
            .WithName("GetStockHistory")
            .RequirePolicy(Policies.Read)
            .WithSummary("Lists the stock movements of a product, newest first.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static Task<StockBalanceResponse> GetBalanceAsync(Guid productId, ISender sender, CancellationToken cancellationToken) =>
        sender.SendAsync(new GetStockBalanceQuery(productId), cancellationToken);

    private static async Task<Created<MovementRegisteredResponse>> RegisterMovementAsync(
        Guid productId,
        RegisterMovementRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(request.ToCommand(productId), cancellationToken);
        return TypedResults.Created($"/api/products/{productId}/stock/movements", result);
    }

    private static Task<PagedResult<StockMovementResponse>> GetHistoryAsync(
        Guid productId,
        [AsParameters] PageRequest page,
        ISender sender,
        CancellationToken cancellationToken) =>
        sender.SendAsync(new GetStockHistoryQuery(productId, page.Page, page.PageSize), cancellationToken);
}
