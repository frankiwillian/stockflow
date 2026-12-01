using Microsoft.AspNetCore.Http.HttpResults;
using StockFlow.Api.Validation;
using StockFlow.Application.Common;
using StockFlow.Application.Stock;

namespace StockFlow.Api.Endpoints;

internal static class StockEndpoints
{
    public static IEndpointRouteBuilder MapStockEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products/{productId:guid}/stock").WithTags("Stock");

        group.MapGet("/", GetBalanceAsync)
            .WithName("GetStockBalance")
            .WithSummary("Gets the on-hand, reserved and available quantities of a product.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/movements", RegisterMovementAsync)
            .WithName("RegisterStockMovement")
            .WithSummary("Registers an inbound, outbound or adjustment movement.")
            .WithDescription(
                "Outbound and negative adjustments cannot leave the balance below zero (422 `stock.insufficient_stock`). " +
                "When two requests change the same balance at once, the second gets 409 `stock.concurrency_conflict`. " +
                "The Location header points to the movement history.")
            .Validate<RegisterMovementRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/movements", GetHistoryAsync)
            .WithName("GetStockHistory")
            .WithSummary("Lists the stock movements of a product, newest first.")
            .Validate<PageRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static Task<StockBalanceResponse> GetBalanceAsync(Guid productId, StockService stock, CancellationToken cancellationToken) =>
        stock.GetBalanceAsync(productId, cancellationToken);

    private static async Task<Created<MovementRegisteredResponse>> RegisterMovementAsync(
        Guid productId,
        RegisterMovementRequest request,
        StockService stock,
        CancellationToken cancellationToken)
    {
        var result = await stock.RegisterMovementAsync(productId, request, cancellationToken);
        return TypedResults.Created($"/api/products/{productId}/stock/movements", result);
    }

    private static Task<PagedResult<StockMovementResponse>> GetHistoryAsync(
        Guid productId,
        [AsParameters] PageRequest page,
        StockService stock,
        CancellationToken cancellationToken) =>
        stock.GetHistoryAsync(productId, page, cancellationToken);
}
