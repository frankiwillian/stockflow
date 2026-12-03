using StockFlow.Domain.Common;
using StockFlow.Domain.Companies;

namespace StockFlow.UnitTests.Domain.Companies;

public class CompanyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_ShouldKeepTheTrimmedName()
    {
        var company = Company.Create("  Loja Centro ", Now);

        company.Id.ShouldNotBe(Guid.Empty);
        (company.Name, company.CreatedAt).ShouldBe(("Loja Centro", Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_WithoutName_ShouldThrow(string? name) =>
        Should.Throw<DomainException>(() => Company.Create(name!, Now)).Code.ShouldBe("company.invalid_name");

    [Fact]
    public void Create_ShouldLimitTheName()
    {
        Company.Create(new string('a', Company.NameMaxLength), Now).Name.Length.ShouldBe(Company.NameMaxLength);

        Should.Throw<DomainException>(() => Company.Create(new string('a', Company.NameMaxLength + 1), Now))
            .Code.ShouldBe("company.invalid_name");
    }
}
