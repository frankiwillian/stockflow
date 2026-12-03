using StockFlow.Application.Common;

namespace StockFlow.UnitTests.Application.Common;

public class TenantContextTests
{
    [Fact]
    public void WithoutCompany_ShouldFailInsteadOfAnsweringNone() =>
        Should.Throw<InvalidOperationException>(() => new TenantContext().TenantId);

    [Fact]
    public void Set_ShouldGiveTheCompanyToTheScope()
    {
        var company = Guid.NewGuid();
        var tenant = new TenantContext();

        tenant.Set(company);
        tenant.Set(company);

        tenant.TenantId.ShouldBe(company);
    }

    // An entity read for one company could otherwise be saved for the other.
    [Fact]
    public void Set_WithAnotherCompany_ShouldThrow()
    {
        var tenant = new TenantContext();
        tenant.Set(Guid.NewGuid());

        Should.Throw<InvalidOperationException>(() => tenant.Set(Guid.NewGuid()));
    }

    [Fact]
    public void Set_WithEmptyId_ShouldThrow() =>
        Should.Throw<ArgumentOutOfRangeException>(() => new TenantContext().Set(Guid.Empty));
}
