using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using StockFlow.Application.Common;

namespace StockFlow.Infrastructure.Persistence;

/// <summary>
/// Used only by `dotnet ef` to build the model for migrations, so creating a migration
/// needs no running database and no user secrets. The connection string is never opened.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<StockFlowDbContext>
{
    public StockFlowDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseSqlServer("Server=design-time-only;Database=StockFlow")
            .Options;

        return new StockFlowDbContext(options, new TenantContext());
    }
}
