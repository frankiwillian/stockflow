using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Common;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;

namespace StockFlow.UnitTests.Application.Purchasing;

public class PurchaseSuggestionHandlersTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = Created.AddHours(3);

    private readonly Mock<IPurchaseSuggestionRepository> suggestions = new();
    private readonly Mock<IProductRepository> products = new();
    private readonly Mock<IUnitOfWork> unitOfWork = new();
    private readonly Mock<ICurrentUser> currentUser = new();
    private readonly FixedTimeProvider clock = new(Now);
    private readonly Product product = Product.Create(Sku.Create("PAR-M8-50"), "Parafuso", 20m, 9);

    public PurchaseSuggestionHandlersTests()
    {
        currentUser.Setup(u => u.Name).Returns("comprador");
        products.Setup(p => p.GetByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(product);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private PurchaseSuggestion GivenSuggestion()
    {
        var suggestion = PurchaseSuggestion.Create(product.Id, 276, 110, 110, Created);
        suggestions.Setup(s => s.GetByIdAsync(suggestion.Id, It.IsAny<CancellationToken>())).ReturnsAsync(suggestion);
        return suggestion;
    }

    private Task<PurchaseSuggestionResponse> ApproveAsync(Guid id) =>
        new ApprovePurchaseSuggestionHandler(suggestions.Object, products.Object, unitOfWork.Object, currentUser.Object, clock)
            .HandleAsync(new ApprovePurchaseSuggestionCommand(id), Ct);

    private Task<PurchaseSuggestionResponse> RejectAsync(Guid id) =>
        new RejectPurchaseSuggestionHandler(suggestions.Object, products.Object, unitOfWork.Object, currentUser.Object, clock)
            .HandleAsync(new RejectPurchaseSuggestionCommand(id), Ct);

    private Task ConsumeAsync() =>
        new CreatePurchaseSuggestion(suggestions.Object, products.Object, clock)
            .ConsumeAsync(new StockBelowReorderPoint(Guid.CreateVersion7(), Created, product.Id, 105, 110, 276), Ct);

    [Fact]
    public async Task StockBelowReorderPoint_ShouldSuggestTheEconomicOrderQuantity()
    {
        PurchaseSuggestion? added = null;
        suggestions.Setup(s => s.Add(It.IsAny<PurchaseSuggestion>())).Callback((PurchaseSuggestion s) => added = s);

        await ConsumeAsync();

        added.ShouldNotBeNull();
        added.ProductId.ShouldBe(product.Id);
        (added.Quantity, added.Available, added.ReorderPoint).ShouldBe((276, 105, 110));
        added.Status.ShouldBe(PurchaseSuggestionStatus.Open);
        added.CreatedAt.ShouldBe(Now);
    }

    // Deleted, or of another company.
    [Fact]
    public async Task StockBelowReorderPoint_WithAProductThatIsNotFound_ShouldAddNothing()
    {
        products.Setup(p => p.GetByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync((Product?)null);

        await Should.ThrowAsync<NotFoundException>(ConsumeAsync);

        suggestions.Verify(s => s.Add(It.IsAny<PurchaseSuggestion>()), Times.Never);
    }

    [Fact]
    public async Task StockBelowReorderPoint_WithAnOpenSuggestion_ShouldAddNothing()
    {
        suggestions.Setup(s => s.HasOpenAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await ConsumeAsync();

        suggestions.Verify(s => s.Add(It.IsAny<PurchaseSuggestion>()), Times.Never);
    }

    [Theory]
    [InlineData(PurchaseSuggestionStatus.Approved)]
    [InlineData(PurchaseSuggestionStatus.Rejected)]
    public async Task Decide_ShouldSaveAndReturnTheDecision(PurchaseSuggestionStatus decision)
    {
        var suggestion = GivenSuggestion();

        var response = await (decision is PurchaseSuggestionStatus.Approved ? ApproveAsync(suggestion.Id) : RejectAsync(suggestion.Id));

        response.ShouldBe(new PurchaseSuggestionResponse
        {
            Id = suggestion.Id,
            ProductId = product.Id,
            Sku = "PAR-M8-50",
            ProductName = "Parafuso",
            Quantity = 276,
            Available = 110,
            ReorderPoint = 110,
            Status = decision,
            CreatedAt = Created,
            DecidedAt = Now,
            DecidedBy = "comprador",
        });
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Decide_WithUnknownId_ShouldThrowNotFound()
    {
        (await Should.ThrowAsync<NotFoundException>(() => ApproveAsync(Guid.NewGuid()))).Code.ShouldBe("purchase_suggestion.not_found");
        (await Should.ThrowAsync<NotFoundException>(() => RejectAsync(Guid.NewGuid()))).Code.ShouldBe("purchase_suggestion.not_found");

        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Decide_TheOpposite_ShouldThrowAndSaveNothing()
    {
        var suggestion = GivenSuggestion();
        suggestion.Approve("outro", Created);

        (await Should.ThrowAsync<DomainException>(() => RejectAsync(suggestion.Id))).Code.ShouldBe("purchase_suggestion.already_decided");

        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
