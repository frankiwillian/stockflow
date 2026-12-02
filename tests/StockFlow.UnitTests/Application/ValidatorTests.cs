using FluentValidation.TestHelper;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Stock;
using StockFlow.Domain.Stock;

namespace StockFlow.UnitTests.Application;

public class ValidatorTests
{
    private static CreateProductCommand ValidCreate() => new(
        Sku: "PAR-M8",
        Name: "Parafuso sextavado M8",
        UnitCost: 1.25m,
        LeadTimeDays: 7,
        ServiceLevel: null,
        PackMultiple: null,
        ManualDailyDemand: null);

    private static RegisterStockMovementCommand Movement(StockMovementType? type, int quantity, string? reason = "Inventário") =>
        new(Guid.NewGuid(), type, quantity, reason, SourceDocument: null);

    [Fact]
    public void CreateProduct_WithValidRequest_ShouldPass()
    {
        new CreateProductCommandValidator().TestValidate(ValidCreate()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void CreateProduct_WithAllOptionalValues_ShouldPass()
    {
        var command = ValidCreate() with { ServiceLevel = 97.5m, PackMultiple = 10, ManualDailyDemand = 0m };

        new CreateProductCommandValidator().TestValidate(command).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void CreateProduct_WithMissingRequiredFields_ShouldFail()
    {
        var command = ValidCreate() with { Sku = "", Name = " ", UnitCost = 0, LeadTimeDays = 0 };

        var result = new CreateProductCommandValidator().TestValidate(command);

        result.ShouldHaveValidationErrorFor(r => r.Sku);
        result.ShouldHaveValidationErrorFor(r => r.Name);
        result.ShouldHaveValidationErrorFor(r => r.UnitCost);
        result.ShouldHaveValidationErrorFor(r => r.LeadTimeDays);
    }

    [Fact]
    public void CreateProduct_WithTooLongValues_ShouldFail()
    {
        var command = ValidCreate() with { Sku = new string('A', 21), Name = new string('a', 201) };

        var result = new CreateProductCommandValidator().TestValidate(command);

        result.ShouldHaveValidationErrorFor(r => r.Sku);
        result.ShouldHaveValidationErrorFor(r => r.Name);
    }

    [Theory]
    [InlineData("AB--C")]
    [InlineData("-ABC")]
    [InlineData("AB C")]
    public void CreateProduct_WithInvalidSkuFormat_ShouldFail(string sku)
    {
        var result = new CreateProductCommandValidator().TestValidate(ValidCreate() with { Sku = sku });

        result.ShouldHaveValidationErrorFor(r => r.Sku);
    }

    [Fact]
    public void CreateProduct_WithInvalidOptionalValues_ShouldFail()
    {
        var command = ValidCreate() with { ServiceLevel = 96m, PackMultiple = 0, ManualDailyDemand = -1m };

        var result = new CreateProductCommandValidator().TestValidate(command);

        result.ShouldHaveValidationErrorFor(r => r.ServiceLevel);
        result.ShouldHaveValidationErrorFor(r => r.PackMultiple);
        result.ShouldHaveValidationErrorFor(r => r.ManualDailyDemand);
    }

    [Fact]
    public void UpdateProduct_WithInvalidValues_ShouldFail()
    {
        var command = new UpdateProductCommand(
            Guid.NewGuid(), Name: "", UnitCost: -1m, LeadTimeDays: 0, ServiceLevel: 50m, PackMultiple: 0, ManualDailyDemand: null);

        var result = new UpdateProductCommandValidator().TestValidate(command);

        result.ShouldHaveValidationErrorFor(r => r.Name);
        result.ShouldHaveValidationErrorFor(r => r.UnitCost);
        result.ShouldHaveValidationErrorFor(r => r.LeadTimeDays);
        result.ShouldHaveValidationErrorFor(r => r.ServiceLevel);
        result.ShouldHaveValidationErrorFor(r => r.PackMultiple);
    }

    [Theory]
    [InlineData(StockMovementType.Inbound, 5)]
    [InlineData(StockMovementType.Outbound, 5)]
    [InlineData(StockMovementType.Adjustment, -5)]
    public void RegisterMovement_WithValidRequest_ShouldPass(StockMovementType type, int quantity)
    {
        new RegisterStockMovementCommandValidator().TestValidate(Movement(type, quantity)).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(StockMovementType.Inbound, 0)]
    [InlineData(StockMovementType.Inbound, -1)]
    [InlineData(StockMovementType.Outbound, 0)]
    [InlineData(StockMovementType.Adjustment, 0)]
    public void RegisterMovement_WithInvalidQuantity_ShouldFail(StockMovementType type, int quantity)
    {
        new RegisterStockMovementCommandValidator().TestValidate(Movement(type, quantity)).ShouldHaveValidationErrorFor(r => r.Quantity);
    }

    [Fact]
    public void RegisterMovement_WithoutType_ShouldFail()
    {
        new RegisterStockMovementCommandValidator().TestValidate(Movement(null, 1)).ShouldHaveValidationErrorFor(r => r.Type);
    }

    [Fact]
    public void RegisterMovement_WithUndefinedType_ShouldFail()
    {
        new RegisterStockMovementCommandValidator().TestValidate(Movement((StockMovementType)99, 1)).ShouldHaveValidationErrorFor(r => r.Type);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void RegisterMovement_AdjustmentWithoutReason_ShouldFail(string? reason)
    {
        var command = Movement(StockMovementType.Adjustment, -1, reason);

        new RegisterStockMovementCommandValidator().TestValidate(command).ShouldHaveValidationErrorFor(r => r.Reason);
    }

    [Fact]
    public void RegisterMovement_WithTooLongTexts_ShouldFail()
    {
        var command = Movement(StockMovementType.Inbound, 1, new string('r', StockMovement.ReasonMaxLength + 1)) with
        {
            SourceDocument = new string('d', StockMovement.SourceDocumentMaxLength + 1),
        };

        var result = new RegisterStockMovementCommandValidator().TestValidate(command);

        result.ShouldHaveValidationErrorFor(r => r.Reason);
        result.ShouldHaveValidationErrorFor(r => r.SourceDocument);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(50, 20)]
    public void Paging_WithinLimits_ShouldPass(int page, int pageSize)
    {
        new ListProductsQueryValidator().TestValidate(new ListProductsQuery(null, page, pageSize)).ShouldNotHaveAnyValidationErrors();
        new GetStockHistoryQueryValidator().TestValidate(new GetStockHistoryQuery(Guid.NewGuid(), page, pageSize)).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(21_474_837, 100)] // Skip would overflow int
    public void Paging_OutOfLimits_ShouldFail(int page, int pageSize)
    {
        new ListProductsQueryValidator().TestValidate(new ListProductsQuery(null, page, pageSize)).IsValid.ShouldBeFalse();
        new GetStockHistoryQueryValidator().TestValidate(new GetStockHistoryQuery(Guid.NewGuid(), page, pageSize)).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Paging_Errors_ShouldUseTheQueryStringNames()
    {
        var result = new ListProductsQueryValidator().TestValidate(new ListProductsQuery(null, Page: 0, PageSize: 0));

        result.Errors.Select(error => error.PropertyName).ShouldBe(["Page", "PageSize"], ignoreOrder: true);
    }

    [Fact]
    public void ListProducts_WithTooLongSearch_ShouldFail()
    {
        var query = new ListProductsQuery(new string('a', ListProductsQuery.MaxSearchLength + 1), 1, 20);

        new ListProductsQueryValidator().TestValidate(query).ShouldHaveValidationErrorFor(q => q.Search);
    }

    [Fact]
    public void PageRequest_Defaults_ShouldBeFirstPageOf20()
    {
        var request = new PageRequest();

        request.Page.ShouldBe(1);
        request.PageSize.ShouldBe(20);
        new PageRequest(3, 20).Skip.ShouldBe(40);
    }
}
