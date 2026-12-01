using StockFlow.Domain.Common;
using StockFlow.Domain.Products;

namespace StockFlow.UnitTests.Domain.Products;

public class SkuTests
{
    [Fact]
    public void Create_WithValidValue_ShouldNormalizeToUpperCase()
    {
        var sku = Sku.Create("abc-123");

        sku.Value.ShouldBe("ABC-123");
    }

    [Fact]
    public void Create_WithSurroundingSpaces_ShouldTrim()
    {
        var sku = Sku.Create("  ABC-123  ");

        sku.Value.ShouldBe("ABC-123");
    }

    [Theory]
    [InlineData("ABC")]
    [InlineData("A1-B2-C3")]
    [InlineData("12345678901234567890")]
    public void Create_WithBoundaryValidValue_ShouldSucceed(string value)
    {
        var sku = Sku.Create(value);

        sku.Value.ShouldBe(value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AB")]
    [InlineData("123456789012345678901")]
    [InlineData("-ABC")]
    [InlineData("ABC-")]
    [InlineData("AB--C")]
    [InlineData("AB C")]
    [InlineData("AB_C")]
    [InlineData("ÁBC")]
    [InlineData("ıbc")] // dotless i upper-cases to ASCII 'I'
    [InlineData("ſku")] // long s upper-cases to ASCII 'S'
    public void Create_WithInvalidFormat_ShouldThrow(string? value)
    {
        var exception = Should.Throw<DomainException>(() => Sku.Create(value));

        exception.Code.ShouldBe("product.invalid_sku");
    }

    [Fact]
    public void Equals_WithSameNormalizedValue_ShouldBeEqual()
    {
        Sku.Create("abc-123").ShouldBe(Sku.Create(" ABC-123 "));
    }

    [Fact]
    public void TryCreate_WithValidValue_ShouldReturnNormalizedSku()
    {
        Sku.TryCreate(" abc-123 ", out var sku).ShouldBeTrue();

        sku.ShouldBe(Sku.Create("ABC-123"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("AB")]
    [InlineData("AB--C")]
    [InlineData("ıbc")]
    public void TryCreate_WithInvalidValue_ShouldReturnFalse(string? value)
    {
        Sku.TryCreate(value, out var sku).ShouldBeFalse();

        sku.ShouldBeNull();
    }
}
