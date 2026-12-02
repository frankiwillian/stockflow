using System.Net;
using System.Net.Http.Json;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Purchasing;
using StockFlow.Domain.Purchasing;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

// Only one test lists without a filter by product: the list covers the whole database.
public class PurchaseSuggestionsEndpointsTests(IsolatedDatabaseFixture database)
    : ApiTestBase(database.ConnectionString), IClassFixture<IsolatedDatabaseFixture>
{
    private const string Route = "/api/purchase-suggestions";
    private static readonly DateTimeOffset Created = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Saved by hand: only the Worker makes suggestions.</summary>
    private async Task<(ProductResponse Product, Guid Id)> GivenSuggestionAsync(int quantity = 276, DateTimeOffset? createdAt = null)
    {
        var product = await CreateProductAsync();
        var suggestion = PurchaseSuggestion.Create(product.Id, quantity, 110, 110, createdAt ?? Created);
        await using var context = database.CreateContext();
        context.PurchaseSuggestions.Add(suggestion);
        await context.SaveChangesAsync(Ct);
        return (product, suggestion.Id);
    }

    private Task<HttpResponseMessage> DecideAsync(Guid id, string decision) =>
        Client.PostAsync($"{Route}/{id}/{decision}", content: null, Ct);

    private async Task<PurchaseSuggestionResponse> DecidedAsync(Guid id, string decision)
    {
        var response = await DecideAsync(id, decision);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PurchaseSuggestionResponse>(Json, Ct))!;
    }

    private async Task<PagedResult<PurchaseSuggestionResponse>> ListAsync(string query) =>
        (await Client.GetFromJsonAsync<PagedResult<PurchaseSuggestionResponse>>(Route + query, Json, Ct))!;

    [Fact]
    public async Task List_ShouldFilterAndPageNewestFirst()
    {
        // In the future, so they come before the ones of the other tests.
        var start = new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var (product, oldest) = await GivenSuggestionAsync(12, start);
        var (_, newest) = await GivenSuggestionAsync(36, start.AddDays(2));
        var (_, approved) = await GivenSuggestionAsync(24, start.AddDays(1));
        await DecidedAsync(approved, "approve");

        var all = await ListAsync("?pageSize=3");
        all.Items.Select(s => s.Id).ShouldBe([newest, approved, oldest]);
        all.TotalCount.ShouldBeGreaterThanOrEqualTo(3);

        (await ListAsync("?status=Open&pageSize=2")).Items.Select(s => s.Id).ShouldBe([newest, oldest]);
        (await ListAsync("?status=Approved&pageSize=1")).Items.ShouldHaveSingleItem().Id.ShouldBe(approved);
        (await ListAsync("?page=3&pageSize=1")).Items.ShouldHaveSingleItem().ShouldBe(new PurchaseSuggestionResponse
        {
            Id = oldest,
            ProductId = product.Id,
            Sku = product.Sku,
            ProductName = product.Name,
            Quantity = 12,
            Available = 110,
            ReorderPoint = 110,
            Status = PurchaseSuggestionStatus.Open,
            CreatedAt = start,
        });
    }

    [Theory]
    [InlineData("?status=Whatever", "request.invalid")]
    [InlineData("?status=99", "request.validation")]
    [InlineData("?page=0", "request.validation")]
    public async Task List_WithInvalidQuery_ShouldReturn400(string query, string code)
    {
        var problem = await ReadProblemAsync(await Client.GetAsync(Route + query, Ct), HttpStatusCode.BadRequest);

        CodeOf(problem).ShouldBe(code);
    }

    [Theory]
    [InlineData("approve", "reject", PurchaseSuggestionStatus.Approved)]
    [InlineData("reject", "approve", PurchaseSuggestionStatus.Rejected)]
    public async Task Decide_ShouldBeRecordedOnceAndBeFinal(string decision, string opposite, PurchaseSuggestionStatus expected)
    {
        var (product, id) = await GivenSuggestionAsync();

        var decided = await DecidedAsync(id, decision);

        decided.Status.ShouldBe(expected);
        decided.Sku.ShouldBe(product.Sku);
        decided.DecidedBy.ShouldBe("anonymous");
        decided.DecidedAt.ShouldNotBeNull();

        (await DecidedAsync(id, decision)).ShouldBe(decided);
        CodeOf(await ReadProblemAsync(await DecideAsync(id, opposite), HttpStatusCode.UnprocessableEntity))
            .ShouldBe("purchase_suggestion.already_decided");
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task Decide_WithUnknownId_ShouldReturn404(string decision)
    {
        var problem = await ReadProblemAsync(await DecideAsync(Guid.NewGuid(), decision), HttpStatusCode.NotFound);

        CodeOf(problem).ShouldBe("purchase_suggestion.not_found");
    }
}
