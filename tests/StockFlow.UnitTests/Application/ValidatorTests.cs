using FluentValidation.TestHelper;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Stock;
using StockFlow.Domain.Stock;

namespace StockFlow.UnitTests.Application;

public class ValidatorTests
{
    private static CreateProductRequest ValidCreate() => new()
    {
        Sku = "PAR-M8",
        Name = "Parafuso sextavado M8",
        UnitCost = 1.25m,
        LeadTimeDays = 7,
    };

    [Fact]
    public void CreateProduct_WithValidRequest_ShouldPass()
    {
        new CreateProductRequestValidator().TestValidate(ValidCreate()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void CreateProduct_WithAllOptionalValues_ShouldPass()
    {
        var request = ValidCreate() with { ServiceLevel = 97.5m, PackMultiple = 10, ManualDailyDemand = 0m };

        new CreateProductRequestValidator().TestValidate(request).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void CreateProduct_WithMissingRequiredFields_ShouldFail()
    {
        var request = ValidCreate() with { Sku = "", Name = " ", UnitCost = 0, LeadTimeDays = 0 };

        var result = new CreateProductRequestValidator().TestValidate(request);

        result.ShouldHaveValidationErrorFor(r => r.Sku);
        result.ShouldHaveValidationErrorFor(r => r.Name);
        result.ShouldHaveValidationErrorFor(r => r.UnitCost);
        result.ShouldHaveValidationErrorFor(r => r.LeadTimeDays);
    }

    [Fact]
    public void CreateProduct_WithTooLongValues_ShouldFail()
    {
        var request = ValidCreate() with { Sku = new string('A', 21), Name = new string('a', 201) };

        var result = new CreateProductRequestValidator().TestValidate(request);

        result.ShouldHaveValidationErrorFor(r => r.Sku);
        result.ShouldHaveValidationErrorFor(r => r.Name);
    }

    [Theory]
    [InlineData("AB--C")]
    [InlineData("-ABC")]
    [InlineData("AB C")]
    public void CreateProduct_WithInvalidSkuFormat_ShouldFail(string sku)
    {
        var result = new CreateProductRequestValidator().TestValidate(ValidCreate() with { Sku = sku });

        result.ShouldHaveValidationErrorFor(r => r.Sku);
    }

    [Fact]
    public void CreateProduct_WithInvalidOptionalValues_ShouldFail()
    {
        var request = ValidCreate() with { ServiceLevel = 96m, PackMultiple = 0, ManualDailyDemand = -1m };

        var result = new CreateProductRequestValidator().TestValidate(request);

        result.ShouldHaveValidationErrorFor(r => r.ServiceLevel);
        result.ShouldHaveValidationErrorFor(r => r.PackMultiple);
        result.ShouldHaveValidationErrorFor(r => r.ManualDailyDemand);
    }

    [Fact]
    public void UpdateProduct_WithInvalidValues_ShouldFail()
    {
        var request = new UpdateProductRequest { Name = "", UnitCost = -1m, LeadTimeDays = 0, ServiceLevel = 50m, PackMultiple = 0 };

        var result = new UpdateProductRequestValidator().TestValidate(request);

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
        var request = new RegisterMovementRequest { Type = type, Quantity = quantity, Reason = "Inventário" };

        new RegisterMovementRequestValidator().TestValidate(request).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(StockMovementType.Inbound, 0)]
    [InlineData(StockMovementType.Inbound, -1)]
    [InlineData(StockMovementType.Outbound, 0)]
    [InlineData(StockMovementType.Adjustment, 0)]
    public void RegisterMovement_WithInvalidQuantity_ShouldFail(StockMovementType type, int quantity)
    {
        var request = new RegisterMovementRequest { Type = type, Quantity = quantity, Reason = "Inventário" };

        new RegisterMovementRequestValidator().TestValidate(request).ShouldHaveValidationErrorFor(r => r.Quantity);
    }

    [Fact]
    public void RegisterMovement_WithoutType_ShouldFail()
    {
        var request = new RegisterMovementRequest { Type = null, Quantity = 1 };

        new RegisterMovementRequestValidator().TestValidate(request).ShouldHaveValidationErrorFor(r => r.Type);
    }

    [Fact]
    public void RegisterMovement_WithUndefinedType_ShouldFail()
    {
        var request = new RegisterMovementRequest { Type = (StockMovementType)99, Quantity = 1 };

        new RegisterMovementRequestValidator().TestValidate(request).ShouldHaveValidationErrorFor(r => r.Type);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void RegisterMovement_AdjustmentWithoutReason_ShouldFail(string? reason)
    {
        var request = new RegisterMovementRequest { Type = StockMovementType.Adjustment, Quantity = -1, Reason = reason };

        new RegisterMovementRequestValidator().TestValidate(request).ShouldHaveValidationErrorFor(r => r.Reason);
    }

    [Fact]
    public void RegisterMovement_WithTooLongTexts_ShouldFail()
    {
        var request = new RegisterMovementRequest
        {
            Type = StockMovementType.Inbound,
            Quantity = 1,
            Reason = new string('r', StockMovement.ReasonMaxLength + 1),
            SourceDocument = new string('d', StockMovement.SourceDocumentMaxLength + 1),
        };

        var result = new RegisterMovementRequestValidator().TestValidate(request);

        result.ShouldHaveValidationErrorFor(r => r.Reason);
        result.ShouldHaveValidationErrorFor(r => r.SourceDocument);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(50, 20)]
    public void PageRequest_WithinLimits_ShouldPass(int page, int pageSize)
    {
        new PageRequestValidator().TestValidate(new PageRequest(page, pageSize)).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(21_474_837, 100)] // Skip would overflow int
    public void PageRequest_OutOfLimits_ShouldFail(int page, int pageSize)
    {
        new PageRequestValidator().TestValidate(new PageRequest(page, pageSize)).IsValid.ShouldBeFalse();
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
