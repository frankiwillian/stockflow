using StockFlow.Domain.Common;
using StockFlow.Domain.Products;

namespace StockFlow.UnitTests.Domain.Products;

public class ProductTests
{
    private static readonly Sku ValidSku = Sku.Create("ABC-123");

    private static Product CreateValid() =>
        Product.Create(ValidSku, "Parafuso sextavado M8", unitCost: 1.25m, leadTimeDays: 7);

    [Fact]
    public void Create_WithValidData_ShouldSetAllProperties()
    {
        var serviceLevel = ServiceLevel.FromPercentage(99m);

        var product = Product.Create(
            ValidSku,
            "  Parafuso sextavado M8  ",
            unitCost: 1.25m,
            leadTimeDays: 7,
            serviceLevel,
            packMultiple: 50,
            manualDailyDemand: 12.5m);

        product.Id.ShouldNotBe(Guid.Empty);
        product.Sku.ShouldBe(ValidSku);
        product.Name.ShouldBe("Parafuso sextavado M8");
        product.UnitCost.ShouldBe(1.25m);
        product.LeadTimeDays.ShouldBe(7);
        product.ServiceLevel.ShouldBe(serviceLevel);
        product.PackMultiple.ShouldBe(50);
        product.ManualDailyDemand.ShouldBe(12.5m);
    }

    [Fact]
    public void Create_WithoutOptionalValues_ShouldUseDefaults()
    {
        var product = CreateValid();

        product.ServiceLevel.ShouldBe(ServiceLevel.Default);
        product.PackMultiple.ShouldBe(1);
        product.ManualDailyDemand.ShouldBeNull();
    }

    [Fact]
    public void Create_TwoProducts_ShouldHaveDifferentIds()
    {
        CreateValid().Id.ShouldNotBe(CreateValid().Id);
    }

    [Fact]
    public void Create_WithNullSku_ShouldThrow()
    {
        Should.Throw<ArgumentNullException>(() => Product.Create(null!, "Parafuso", 1m, 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    public void Create_WithNonPositiveUnitCost_ShouldThrow(double unitCost)
    {
        var exception = Should.Throw<DomainException>(() =>
            Product.Create(ValidSku, "Parafuso", (decimal)unitCost, leadTimeDays: 7));

        exception.Code.ShouldBe("product.invalid_unit_cost");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithLeadTimeBelowOneDay_ShouldThrow(int leadTimeDays)
    {
        var exception = Should.Throw<DomainException>(() =>
            Product.Create(ValidSku, "Parafuso", 1m, leadTimeDays));

        exception.Code.ShouldBe("product.invalid_lead_time");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankName_ShouldThrow(string? name)
    {
        var exception = Should.Throw<DomainException>(() =>
            Product.Create(ValidSku, name!, 1m, 1));

        exception.Code.ShouldBe("product.invalid_name");
    }

    [Fact]
    public void Create_WithNameAtMaxLength_ShouldSucceed()
    {
        var name = new string('a', Product.NameMaxLength);

        Product.Create(ValidSku, name, 1m, 1).Name.ShouldBe(name);
    }

    [Fact]
    public void Create_WithNameOver200Chars_ShouldThrow()
    {
        var exception = Should.Throw<DomainException>(() =>
            Product.Create(ValidSku, new string('a', Product.NameMaxLength + 1), 1m, 1));

        exception.Code.ShouldBe("product.invalid_name");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Create_WithPackMultipleBelowOne_ShouldThrow(int packMultiple)
    {
        var exception = Should.Throw<DomainException>(() =>
            Product.Create(ValidSku, "Parafuso", 1m, 1, packMultiple: packMultiple));

        exception.Code.ShouldBe("product.invalid_pack_multiple");
    }

    [Fact]
    public void Create_WithZeroManualDemand_ShouldSucceed()
    {
        Product.Create(ValidSku, "Parafuso", 1m, 1, manualDailyDemand: 0m).ManualDailyDemand.ShouldBe(0m);
    }

    [Fact]
    public void Create_WithNegativeManualDemand_ShouldThrow()
    {
        var exception = Should.Throw<DomainException>(() =>
            Product.Create(ValidSku, "Parafuso", 1m, 1, manualDailyDemand: -0.5m));

        exception.Code.ShouldBe("product.invalid_manual_demand");
    }

    [Fact]
    public void Create_WithUnitCostOver4Decimals_ShouldThrow()
    {
        var exception = Should.Throw<DomainException>(() =>
            Product.Create(ValidSku, "Parafuso", 0.00001m, 1));

        exception.Code.ShouldBe("product.invalid_unit_cost");
    }

    [Fact]
    public void Create_WithManualDemandOver4Decimals_ShouldThrow()
    {
        var exception = Should.Throw<DomainException>(() =>
            Product.Create(ValidSku, "Parafuso", 1m, 1, manualDailyDemand: 1.23456m));

        exception.Code.ShouldBe("product.invalid_manual_demand");
    }

    [Fact]
    public void Create_With4Decimals_ShouldSucceed()
    {
        var product = Product.Create(ValidSku, "Parafuso", 0.0001m, 1, manualDailyDemand: 1.2345m);

        product.UnitCost.ShouldBe(0.0001m);
        product.ManualDailyDemand.ShouldBe(1.2345m);
    }

    [Fact]
    public void Create_WithTrailingZerosBeyond4Decimals_ShouldSucceed()
    {
        // 1.250000 has scale 6 but no significant digit past the 4th decimal place.
        Product.Create(ValidSku, "Parafuso", 1.250000m, 1).UnitCost.ShouldBe(1.25m);
    }

    [Fact]
    public void Create_WithValuesAtMaximum_ShouldSucceed()
    {
        var product = Product.Create(ValidSku, "Parafuso", Product.MaxDecimalValue, 1, manualDailyDemand: Product.MaxDecimalValue);

        product.UnitCost.ShouldBe(Product.MaxDecimalValue);
    }

    [Fact]
    public void Create_WithUnitCostAboveMaximum_ShouldThrow()
    {
        var exception = Should.Throw<DomainException>(() =>
            Product.Create(ValidSku, "Parafuso", Product.MaxDecimalValue + 0.0001m, 1));

        exception.Code.ShouldBe("product.invalid_unit_cost");
    }

    [Fact]
    public void Create_WithManualDemandAboveMaximum_ShouldThrow()
    {
        var exception = Should.Throw<DomainException>(() =>
            Product.Create(ValidSku, "Parafuso", 1m, 1, manualDailyDemand: Product.MaxDecimalValue + 1m));

        exception.Code.ShouldBe("product.invalid_manual_demand");
    }

    [Fact]
    public void Update_WithValidData_ShouldChangeValues()
    {
        var product = CreateValid();
        var serviceLevel = ServiceLevel.FromPercentage(90m);

        product.Update("Parafuso M10", unitCost: 2m, leadTimeDays: 14, serviceLevel, packMultiple: 10, manualDailyDemand: 3m);

        product.Name.ShouldBe("Parafuso M10");
        product.UnitCost.ShouldBe(2m);
        product.LeadTimeDays.ShouldBe(14);
        product.ServiceLevel.ShouldBe(serviceLevel);
        product.PackMultiple.ShouldBe(10);
        product.ManualDailyDemand.ShouldBe(3m);
        product.Sku.ShouldBe(ValidSku);
    }

    [Fact]
    public void Update_WithSurroundingSpacesInName_ShouldTrim()
    {
        var product = CreateValid();

        product.Update("  Parafuso M10  ", 1m, 1, ServiceLevel.Default, 1, null);

        product.Name.ShouldBe("Parafuso M10");
    }

    [Fact]
    public void Update_WithInvalidData_ShouldThrowAndKeepPreviousValues()
    {
        var product = Product.Create(
            ValidSku, "Parafuso sextavado M8", 1.25m, 7, ServiceLevel.FromPercentage(99m), packMultiple: 5, manualDailyDemand: 4m);

        Should.Throw<DomainException>(() =>
            product.Update("Parafuso M10", unitCost: 2m, leadTimeDays: 14, ServiceLevel.Default, packMultiple: 10, manualDailyDemand: -1m));

        product.Name.ShouldBe("Parafuso sextavado M8");
        product.UnitCost.ShouldBe(1.25m);
        product.LeadTimeDays.ShouldBe(7);
        product.ServiceLevel.ShouldBe(ServiceLevel.FromPercentage(99m));
        product.PackMultiple.ShouldBe(5);
        product.ManualDailyDemand.ShouldBe(4m);
    }

    [Fact]
    public void Update_WithNullServiceLevel_ShouldThrow()
    {
        var product = CreateValid();

        Should.Throw<ArgumentNullException>(() =>
            product.Update("Parafuso", 1m, 1, null!, 1, null));
    }
}
