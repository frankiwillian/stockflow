using Microsoft.AspNetCore.Http.HttpResults;
using StockFlow.Api.Auth;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Sales;
using StockFlow.Domain.Sales;

namespace StockFlow.Api.Endpoints;

// Validation runs in the Application pipeline (ValidationBehavior); ProducesValidationProblem documents its 400.
internal static class SalesOrderEndpoints
{
    private const string ConcurrencyNote =
        "When another request or the Worker changes the same order or stock at once, the answer is 409: try again.";

    public static IEndpointRouteBuilder MapSalesOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sales-orders").WithTags("Sales orders");

        group.MapPost("/", CreateAsync)
            .WithName("CreateSalesOrder")
            .RequirePolicy(Policies.ManageSalesOrders)
            .WithSummary("Creates a sales order. Its stock is reserved right after.")
            .WithDescription(
                "The order is answered as `Created`. The Worker reserves it right after, usually within 2 seconds: get the order to see the result. " +
                "Reservation is all or nothing: when every item has available stock the order is `Reserved`; " +
                "otherwise nothing is reserved and the order is `AwaitingStock` until stock arrives. " +
                "An unknown product answers 404 `product.not_found`. " + ConcurrencyNote)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/", ListAsync)
            .WithName("ListSalesOrders")
            .RequirePolicy(Policies.Read)
            .WithSummary("Lists the sales orders, newest first.")
            .WithDescription(
                "Each order comes with how many items it has: get the order to see them. " +
                "Filter with `status`: `Created`, `AwaitingStock`, `Reserved`, `Shipped` or `Cancelled`.")
            .ProducesValidationProblem();

        group.MapGet("/{id:guid}", GetAsync)
            .WithName("GetSalesOrder")
            .RequirePolicy(Policies.Read)
            .WithSummary("Gets one sales order.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/ship", ShipAsync)
            .WithName("ShipSalesOrder")
            .RequirePolicy(Policies.ManageSalesOrders)
            .WithSummary("Ships a reserved order: its stock leaves the on-hand balance and the reservation.")
            .WithDescription(
                "Records one `Sale` movement per item, with the order number (such as SO-000123) as source document. " +
                "Shipping a shipped order changes nothing. Orders that are not reserved answer 422 `sales_order.invalid_status`. " +
                ConcurrencyNote)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/cancel", CancelAsync)
            .WithName("CancelSalesOrder")
            .RequirePolicy(Policies.ManageSalesOrders)
            .WithSummary("Cancels an order that has not shipped and gives back its reservation.")
            .WithDescription(
                "Cancelling a cancelled order changes nothing. Shipped orders answer 422 `sales_order.invalid_status`. " +
                ConcurrencyNote)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/reserve", ReserveAsync)
            .WithName("ReserveSalesOrder")
            .RequirePolicy(Policies.ManageSalesOrders)
            .WithSummary("Tries to reserve an order now, without waiting for the Worker.")
            .WithDescription(
                "The order stays `AwaitingStock` while any item is short; a reserved order is left as it is. " +
                "Shipped and cancelled orders answer 422 `sales_order.invalid_status`. " + ConcurrencyNote)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    private static async Task<Created<SalesOrderResponse>> CreateAsync(
        CreateSalesOrderRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var order = await sender.SendAsync(request.ToCommand(), cancellationToken);
        return TypedResults.Created($"/api/sales-orders/{order.Id}", order);
    }

    private static Task<PagedResult<SalesOrderSummaryResponse>> ListAsync(
        SalesOrderStatus? status,
        [AsParameters] PageRequest page,
        ISender sender,
        CancellationToken cancellationToken) =>
        sender.SendAsync(new ListSalesOrdersQuery(status, page.Page, page.PageSize), cancellationToken);

    private static Task<SalesOrderResponse> GetAsync(Guid id, ISender sender, CancellationToken cancellationToken) =>
        sender.SendAsync(new GetSalesOrderQuery(id), cancellationToken);

    private static Task<SalesOrderResponse> ShipAsync(Guid id, ISender sender, CancellationToken cancellationToken) =>
        sender.SendAsync(new ShipSalesOrderCommand(id), cancellationToken);

    private static Task<SalesOrderResponse> CancelAsync(Guid id, ISender sender, CancellationToken cancellationToken) =>
        sender.SendAsync(new CancelSalesOrderCommand(id), cancellationToken);

    private static Task<SalesOrderResponse> ReserveAsync(Guid id, ISender sender, CancellationToken cancellationToken) =>
        sender.SendAsync(new ReserveSalesOrderCommand(id), cancellationToken);
}
