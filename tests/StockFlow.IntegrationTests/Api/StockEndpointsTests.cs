using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using StockFlow.Application.Common;
using StockFlow.Application.Stock;
using StockFlow.Domain.Stock;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

public class StockEndpointsTests(SqlServerFixture database) : ApiTestBase(database)
{
    private async Task<HttpResponseMessage> RegisterAsync(Guid productId, StockMovementType type, int quantity, string? reason = null) =>
        await Client.PostAsJsonAsync(
            $"/api/products/{productId}/stock/movements",
            new RegisterMovementRequest { Type = type, Quantity = quantity, Reason = reason, SourceDocument = "NF-1" },
            Json,
            Ct);

    [Fact]
    public async Task RegisterInbound_ShouldIncreaseBalance()
    {
        var product = await CreateProductAsync();

        var response = await RegisterAsync(product.Id, StockMovementType.Inbound, 100);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var result = (await response.Content.ReadFromJsonAsync<MovementRegisteredResponse>(Json, Ct))!;
        result.Movement.Type.ShouldBe(StockMovementType.Inbound);
        result.Movement.Quantity.ShouldBe(100);
        result.Movement.BalanceAfter.ShouldBe(100);
        result.Movement.User.ShouldBe("anonymous");
        result.Movement.SourceDocument.ShouldBe("NF-1");
        result.Balance.OnHand.ShouldBe(100);
    }

    [Fact]
    public async Task RegisterMovement_ShouldAcceptTypeAsString()
    {
        var product = await CreateProductAsync();
        var body = JsonContent.Create(new { type = "inbound", quantity = 5 });

        var response = await Client.PostAsync($"/api/products/{product.Id}/stock/movements", body, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        json["movement"]!["type"]!.GetValue<string>().ShouldBe("Inbound");
    }

    [Fact]
    public async Task RegisterOutbound_ShouldDecreaseBalance()
    {
        var product = await CreateProductAsync();
        await RegisterAsync(product.Id, StockMovementType.Inbound, 10);

        var response = await RegisterAsync(product.Id, StockMovementType.Outbound, 4);

        var result = (await response.Content.ReadFromJsonAsync<MovementRegisteredResponse>(Json, Ct))!;
        result.Movement.Quantity.ShouldBe(-4);
        result.Balance.OnHand.ShouldBe(6);
    }

    [Fact]
    public async Task RegisterOutbound_AboveBalance_ShouldReturn422()
    {
        var product = await CreateProductAsync();
        await RegisterAsync(product.Id, StockMovementType.Inbound, 3);

        var response = await RegisterAsync(product.Id, StockMovementType.Outbound, 4);

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.UnprocessableEntity)).ShouldBe("stock.insufficient_stock");
        (await Client.GetFromJsonAsync<StockBalanceResponse>($"/api/products/{product.Id}/stock", Json, Ct))!.OnHand.ShouldBe(3);
    }

    [Fact]
    public async Task RegisterAdjustment_ShouldApplySignedDifference()
    {
        var product = await CreateProductAsync();
        await RegisterAsync(product.Id, StockMovementType.Inbound, 10);

        var response = await RegisterAsync(product.Id, StockMovementType.Adjustment, -2, "Avaria");

        var result = (await response.Content.ReadFromJsonAsync<MovementRegisteredResponse>(Json, Ct))!;
        result.Movement.Reason.ShouldBe("Avaria");
        result.Balance.OnHand.ShouldBe(8);
    }

    [Fact]
    public async Task RegisterAdjustment_BelowZero_ShouldReturn422()
    {
        var product = await CreateProductAsync();
        await RegisterAsync(product.Id, StockMovementType.Inbound, 2);

        var response = await RegisterAsync(product.Id, StockMovementType.Adjustment, -3, "Avaria");

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.UnprocessableEntity)).ShouldBe("stock.insufficient_stock");
    }

    [Fact]
    public async Task RegisterAdjustment_WithoutReason_ShouldReturn400()
    {
        var product = await CreateProductAsync();

        var response = await RegisterAsync(product.Id, StockMovementType.Adjustment, 5);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task RegisterMovement_ForUnknownProduct_ShouldReturn404()
    {
        var response = await RegisterAsync(Guid.NewGuid(), StockMovementType.Inbound, 1);

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.NotFound)).ShouldBe("product.not_found");
    }

    [Fact]
    public async Task GetBalance_ShouldReturnOnHandReservedAvailable()
    {
        var product = await CreateProductAsync();
        await RegisterAsync(product.Id, StockMovementType.Inbound, 7);

        var balance = await Client.GetFromJsonAsync<StockBalanceResponse>($"/api/products/{product.Id}/stock", Json, Ct);

        balance.ShouldBe(new StockBalanceResponse { ProductId = product.Id, OnHand = 7, Reserved = 0, Available = 7 });
    }

    [Fact]
    public async Task GetBalance_ForUnknownProduct_ShouldReturn404()
    {
        var response = await Client.GetAsync($"/api/products/{Guid.NewGuid()}/stock", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetHistory_ShouldBeNewestFirstAndPaged()
    {
        var product = await CreateProductAsync();
        await RegisterAsync(product.Id, StockMovementType.Inbound, 10);
        await RegisterAsync(product.Id, StockMovementType.Outbound, 1);
        await RegisterAsync(product.Id, StockMovementType.Adjustment, -2, "Avaria");

        var page1 = await Client.GetFromJsonAsync<PagedResult<StockMovementResponse>>(
            $"/api/products/{product.Id}/stock/movements?pageSize=2", Json, Ct);
        var page2 = await Client.GetFromJsonAsync<PagedResult<StockMovementResponse>>(
            $"/api/products/{product.Id}/stock/movements?page=2&pageSize=2", Json, Ct);

        page1!.TotalCount.ShouldBe(3);
        page1.Items.Select(m => m.Type).ShouldBe([StockMovementType.Adjustment, StockMovementType.Outbound]);
        page2!.Items.ShouldHaveSingleItem().Type.ShouldBe(StockMovementType.Inbound);
    }

    [Fact]
    public async Task GetHistory_WithoutMovements_ShouldReturnEmptyPage()
    {
        var product = await CreateProductAsync();

        var page = await Client.GetFromJsonAsync<PagedResult<StockMovementResponse>>(
            $"/api/products/{product.Id}/stock/movements", Json, Ct);

        page!.TotalCount.ShouldBe(0);
        page.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetHistory_ForUnknownProduct_ShouldReturn404()
    {
        var response = await Client.GetAsync($"/api/products/{Guid.NewGuid()}/stock/movements", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
