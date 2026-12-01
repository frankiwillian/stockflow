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
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/movements", RegisterMovementAsync)
            .WithName("RegisterStockMovement")
            .Validate<RegisterMovementRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/movements", GetHistoryAsync)
            .WithName("GetStockHistory")
            .Validate<PageRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    /// <summary>Gets the on-hand, reserved and available quantities of a product.</summary>
    private static Task<StockBalanceResponse> GetBalanceAsync(Guid productId, StockService stock, CancellationToken cancellationToken) =>
        stock.GetBalanceAsync(productId, cancellationToken);

    /// <summary>Registers an inbound, outbound or adjustment movement.</summary>
    /// <remarks>
    /// Outbound and negative adjustments cannot leave the balance below zero (422 <c>stock.insufficient_stock</c>).
    /// Two concurrent changes to the same balance: the second gets 409 <c>stock.concurrency_conflict</c>.
    /// </remarks>
    private static async Task<Created<MovementRegisteredResponse>> RegisterMovementAsync(
        Guid productId,
        RegisterMovementRequest request,
        StockService stock,
        CancellationToken cancellationToken)
    {
        var result = await stock.RegisterMovementAsync(productId, request, cancellationToken);
        return TypedResults.Created($"/api/products/{productId}/stock/movements", result);
    }

    /// <summary>Lists the stock movements of a product, newest first.</summary>
    /// <param name="productId">Product id.</param>
    /// <param name="page">Page number and size.</param>
    /// <param name="stock">Stock use cases.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    private static Task<PagedResult<StockMovementResponse>> GetHistoryAsync(
        Guid productId,
        [AsParameters] PageRequest page,
        StockService stock,
        CancellationToken cancellationToken) =>
        stock.GetHistoryAsync(productId, page, cancellationToken);
}
