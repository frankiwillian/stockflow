using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Common;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

// Only one test looks at the whole list, so the orders of the others come after the ones it has just made or are filtered out.
public class SalesOrdersEndpointsTests(IsolatedDatabaseFixture database)
    : ApiTestBase(database.ConnectionString), IClassFixture<IsolatedDatabaseFixture>
{
    private async Task<Guid> CreateProductWithStockAsync(int onHand)
    {
        var product = await CreateProductAsync();
        if (onHand > 0)
        {
            await RegisterAsync(product.Id, StockMovementType.Inbound, onHand);
        }

        return product.Id;
    }

    private Task<HttpResponseMessage> RegisterAsync(Guid productId, StockMovementType type, int quantity) =>
        Client.PostAsJsonAsync(
            $"/api/products/{productId}/stock/movements",
            new RegisterMovementRequest { Type = type, Quantity = quantity, SourceDocument = "NF-1" },
            Json,
            Ct);

    private Task<HttpResponseMessage> PostOrderAsync(params (Guid ProductId, int Quantity)[] items) =>
        Client.PostAsJsonAsync(
            "/api/sales-orders",
            new CreateSalesOrderRequest
            {
                CustomerName = "Loja Centro",
                Items = [.. items.Select(i => new SalesOrderLine { ProductId = i.ProductId, Quantity = i.Quantity })],
            },
            Json,
            Ct);

    private async Task<SalesOrderResponse> CreateOrderAsync(params (Guid ProductId, int Quantity)[] items)
    {
        var response = await PostOrderAsync(items);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<SalesOrderResponse>(Json, Ct))!;
    }

    /// <summary>Only the Api runs in these tests, so the reservation that the Worker would do is asked for by hand.</summary>
    private async Task<SalesOrderResponse> CreateAndReserveOrderAsync(params (Guid ProductId, int Quantity)[] items) =>
        await ActOkAsync((await CreateOrderAsync(items)).Id, "reserve");

    private Task<HttpResponseMessage> ActAsync(Guid orderId, string action) =>
        Client.PostAsync($"/api/sales-orders/{orderId}/{action}", content: null, Ct);

    private async Task<SalesOrderResponse> ActOkAsync(Guid orderId, string action)
    {
        var response = await ActAsync(orderId, action);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<SalesOrderResponse>(Json, Ct))!;
    }

    private async Task<StockBalanceResponse> BalanceAsync(Guid productId) =>
        (await Client.GetFromJsonAsync<StockBalanceResponse>($"/api/products/{productId}/stock", Json, Ct))!;

    private async Task<IReadOnlyList<StockMovementResponse>> HistoryAsync(Guid productId) =>
        (await Client.GetFromJsonAsync<PagedResult<StockMovementResponse>>($"/api/products/{productId}/stock/movements", Json, Ct))!.Items;

    [Fact]
    public async Task Create_ShouldReturn201WithoutReserving()
    {
        var productId = await CreateProductWithStockAsync(10);

        var response = await PostOrderAsync((productId, 3));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var order = (await response.Content.ReadFromJsonAsync<SalesOrderResponse>(Json, Ct))!;
        response.Headers.Location!.OriginalString.ShouldBe($"/api/sales-orders/{order.Id}");
        order.Status.ShouldBe(SalesOrderStatus.Created);
        order.DocumentNumber.ShouldBe($"SO-{order.Number:D6}");
        order.CustomerName.ShouldBe("Loja Centro");
        order.CreatedBy.ShouldBe("gestor");
        var item = order.Items.ShouldHaveSingleItem();
        item.ProductId.ShouldBe(productId);
        item.Quantity.ShouldBe(3);

        var balance = await BalanceAsync(productId);
        balance.OnHand.ShouldBe(10);
        balance.Reserved.ShouldBe(0);
        balance.Available.ShouldBe(10);
    }

    [Fact]
    public async Task Reserve_WhenAnyItemIsShort_ShouldReserveNothingAndAwaitStock()
    {
        var withStock = await CreateProductWithStockAsync(10);
        var scarce = await CreateProductWithStockAsync(1);

        var order = await CreateAndReserveOrderAsync((withStock, 3), (scarce, 2));

        order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        (await BalanceAsync(withStock)).Reserved.ShouldBe(0);
        (await BalanceAsync(scarce)).Reserved.ShouldBe(0);
    }

    [Fact]
    public async Task Create_ShouldNumberOrdersInSequence()
    {
        var productId = await CreateProductWithStockAsync(0);

        var first = await CreateOrderAsync((productId, 1));
        var second = await CreateOrderAsync((productId, 1));

        second.Number.ShouldBeGreaterThan(first.Number);
    }

    [Fact]
    public async Task Create_WithUnknownProduct_ShouldReturn404()
    {
        var response = await PostOrderAsync((Guid.NewGuid(), 1));

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.NotFound)).ShouldBe("product.not_found");
    }

    [Fact]
    public async Task Create_WithInvalidItems_ShouldReturn400WithTheItemErrors()
    {
        var response = await PostOrderAsync((Guid.Empty, 0));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json, Ct))!;
        problem.Errors.Keys.ShouldBe(["Items[0].ProductId", "Items[0].Quantity"], ignoreOrder: true);
    }

    [Fact]
    public async Task Get_ShouldReturnTheOrder()
    {
        var productId = await CreateProductWithStockAsync(5);
        var created = await CreateOrderAsync((productId, 2));

        var order = await Client.GetFromJsonAsync<SalesOrderResponse>($"/api/sales-orders/{created.Id}", Json, Ct);

        order.ShouldNotBeNull();
        order.Number.ShouldBe(created.Number);
        order.Status.ShouldBe(SalesOrderStatus.Created);
        order.Items.ShouldHaveSingleItem().Quantity.ShouldBe(2);
    }

    [Fact]
    public async Task EveryAnswer_ShouldNameTheProducts()
    {
        var product = await CreateProductAsync(NewProduct(name: "Porca sextavada M8"));
        await RegisterAsync(product.Id, StockMovementType.Inbound, 5);
        SalesOrderItemResponse[] expected =
            [new() { ProductId = product.Id, Sku = product.Sku, ProductName = "Porca sextavada M8", Quantity = 2 }];

        var created = await CreateOrderAsync((product.Id, 2));

        created.Items.ShouldBe(expected);
        (await Client.GetFromJsonAsync<SalesOrderResponse>($"/api/sales-orders/{created.Id}", Json, Ct))!.Items.ShouldBe(expected);
        (await ActOkAsync(created.Id, "reserve")).Items.ShouldBe(expected);
        (await ActOkAsync(created.Id, "ship")).Items.ShouldBe(expected);
    }

    private async Task<PagedResult<SalesOrderSummaryResponse>> ListAsync(string query) =>
        (await Client.GetFromJsonAsync<PagedResult<SalesOrderSummaryResponse>>("/api/sales-orders" + query, Json, Ct))!;

    [Fact]
    public async Task List_ShouldFilterAndPageNewestFirst()
    {
        var first = await CreateProductWithStockAsync(10);
        var second = await CreateProductWithStockAsync(0);
        var oldest = await CreateOrderAsync((first, 1), (second, 1));
        var reserved = await CreateAndReserveOrderAsync((first, 3));
        var newest = await CreateOrderAsync((first, 1));

        var all = await ListAsync("?pageSize=3");
        all.Items.Select(o => o.Id).ShouldBe([newest.Id, reserved.Id, oldest.Id]);
        all.TotalCount.ShouldBeGreaterThanOrEqualTo(3);
        (await ListAsync("?page=2&pageSize=1")).Items.ShouldHaveSingleItem().Id.ShouldBe(reserved.Id);
        (await ListAsync("?status=Created&pageSize=2")).Items.Select(o => o.Id).ShouldBe([newest.Id, oldest.Id]);

        var summary = (await ListAsync("?status=Reserved&pageSize=1")).Items.ShouldHaveSingleItem();
        summary.ShouldBe(new SalesOrderSummaryResponse
        {
            Id = reserved.Id,
            Number = reserved.Number,
            DocumentNumber = reserved.DocumentNumber,
            CustomerName = "Loja Centro",
            Status = SalesOrderStatus.Reserved,
            ItemCount = 1,
            CreatedAt = reserved.CreatedAt,
            CreatedBy = "gestor",
            StatusChangedAt = reserved.StatusChangedAt,
        });
        all.Items[2].ItemCount.ShouldBe(2);
    }

    [Theory]
    [InlineData("?status=Whatever", "request.invalid")]
    [InlineData("?status=99", "request.validation")]
    [InlineData("?page=0", "request.validation")]
    public async Task List_WithInvalidQuery_ShouldReturn400(string query, string code)
    {
        var problem = await ReadProblemAsync(await Client.GetAsync("/api/sales-orders" + query, Ct), HttpStatusCode.BadRequest);

        CodeOf(problem).ShouldBe(code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/ship")]
    [InlineData("/cancel")]
    [InlineData("/reserve")]
    public async Task UnknownOrder_ShouldReturn404(string action)
    {
        var url = $"/api/sales-orders/{Guid.NewGuid()}{action}";

        var response = action.Length == 0 ? await Client.GetAsync(url, Ct) : await Client.PostAsync(url, content: null, Ct);

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.NotFound)).ShouldBe("sales_order.not_found");
    }

    [Fact]
    public async Task Ship_ShouldTakeTheStockWithASaleMovementReferencingTheOrder()
    {
        var productId = await CreateProductWithStockAsync(10);
        var created = await CreateAndReserveOrderAsync((productId, 3));

        var order = await ActOkAsync(created.Id, "ship");

        order.Status.ShouldBe(SalesOrderStatus.Shipped);
        var balance = await BalanceAsync(productId);
        balance.OnHand.ShouldBe(7);
        balance.Reserved.ShouldBe(0);
        balance.Available.ShouldBe(7);
        var sale = (await HistoryAsync(productId))[0];
        sale.Type.ShouldBe(StockMovementType.Sale);
        sale.Quantity.ShouldBe(-3);
        sale.BalanceAfter.ShouldBe(7);
        sale.SourceDocument.ShouldBe(created.DocumentNumber);
        sale.User.ShouldBe("gestor");
    }

    [Fact]
    public async Task Ship_Twice_ShouldNotTakeTheStockTwice()
    {
        var productId = await CreateProductWithStockAsync(10);
        var created = await CreateAndReserveOrderAsync((productId, 3));

        await ActOkAsync(created.Id, "ship");
        var again = await ActOkAsync(created.Id, "ship");

        again.Status.ShouldBe(SalesOrderStatus.Shipped);
        (await BalanceAsync(productId)).OnHand.ShouldBe(7);
        (await HistoryAsync(productId)).Count(m => m.Type == StockMovementType.Sale).ShouldBe(1);
    }

    [Fact]
    public async Task Ship_WhenAwaitingStock_ShouldReturn422()
    {
        var productId = await CreateProductWithStockAsync(0);
        var created = await CreateAndReserveOrderAsync((productId, 3));

        var response = await ActAsync(created.Id, "ship");

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.UnprocessableEntity)).ShouldBe("sales_order.invalid_status");
    }

    [Fact]
    public async Task Cancel_WhenReserved_ShouldGiveTheReservationBack()
    {
        var productId = await CreateProductWithStockAsync(10);
        var created = await CreateAndReserveOrderAsync((productId, 3));

        var order = await ActOkAsync(created.Id, "cancel");

        order.Status.ShouldBe(SalesOrderStatus.Cancelled);
        var balance = await BalanceAsync(productId);
        balance.OnHand.ShouldBe(10);
        balance.Reserved.ShouldBe(0);
        (await HistoryAsync(productId)).ShouldAllBe(m => m.Type != StockMovementType.Sale);
    }

    [Fact]
    public async Task Cancel_Twice_ShouldSucceedBothTimes()
    {
        var productId = await CreateProductWithStockAsync(10);
        var created = await CreateAndReserveOrderAsync((productId, 3));

        await ActOkAsync(created.Id, "cancel");
        var again = await ActOkAsync(created.Id, "cancel");

        again.Status.ShouldBe(SalesOrderStatus.Cancelled);
        (await BalanceAsync(productId)).Reserved.ShouldBe(0);
    }

    [Fact]
    public async Task Cancel_WhenShipped_ShouldReturn422()
    {
        var productId = await CreateProductWithStockAsync(10);
        var created = await CreateAndReserveOrderAsync((productId, 3));
        await ActOkAsync(created.Id, "ship");

        var response = await ActAsync(created.Id, "cancel");

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.UnprocessableEntity)).ShouldBe("sales_order.invalid_status");
        (await BalanceAsync(productId)).OnHand.ShouldBe(7);
    }

    [Fact]
    public async Task Reserve_AfterInbound_ShouldReserveTheWaitingOrder()
    {
        var productId = await CreateProductWithStockAsync(0);
        var created = await CreateAndReserveOrderAsync((productId, 3));
        await RegisterAsync(productId, StockMovementType.Inbound, 5);

        var order = await ActOkAsync(created.Id, "reserve");

        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        (await BalanceAsync(productId)).Reserved.ShouldBe(3);
    }

    [Fact]
    public async Task Reserve_StillShort_ShouldKeepTheOrderWaiting()
    {
        var productId = await CreateProductWithStockAsync(0);
        var created = await CreateAndReserveOrderAsync((productId, 3));
        await RegisterAsync(productId, StockMovementType.Inbound, 2);

        var order = await ActOkAsync(created.Id, "reserve");

        order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        (await BalanceAsync(productId)).Reserved.ShouldBe(0);
    }

    [Fact]
    public async Task ManualOutbound_ShouldOnlyTakeTheAvailableStock()
    {
        var productId = await CreateProductWithStockAsync(10);
        await CreateAndReserveOrderAsync((productId, 8));

        var tooMuch = await RegisterAsync(productId, StockMovementType.Outbound, 3);
        var available = await RegisterAsync(productId, StockMovementType.Outbound, 2);

        CodeOf(await ReadProblemAsync(tooMuch, HttpStatusCode.UnprocessableEntity)).ShouldBe("stock.insufficient_stock");
        available.StatusCode.ShouldBe(HttpStatusCode.Created);
        var balance = await BalanceAsync(productId);
        balance.OnHand.ShouldBe(8);
        balance.Reserved.ShouldBe(8);
        balance.Available.ShouldBe(0);
    }

    [Fact]
    public async Task DeleteProduct_WithASalesOrder_ShouldReturn409()
    {
        // No movements yet, so only the order (AwaitingStock) refers to the product.
        var productId = await CreateProductWithStockAsync(0);
        await CreateAndReserveOrderAsync((productId, 1));

        var response = await Client.DeleteAsync($"/api/products/{productId}", Ct);

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.Conflict)).ShouldBe("conflict.related_records");
        (await Client.GetAsync($"/api/products/{productId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RegisterMovement_WithSaleType_ShouldReturn400()
    {
        var productId = await CreateProductWithStockAsync(10);

        var response = await RegisterAsync(productId, StockMovementType.Sale, 1);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json, Ct))!;
        problem.Errors.ShouldContainKey("Type");
        (await BalanceAsync(productId)).OnHand.ShouldBe(10);
    }
}
