using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.IntegrationTests.Persistence;

public class DapperQueriesTests(SqlServerFixture database)
{
    private const int FakeTransientError = 50_001;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Same kind of retry strategy as the Api, plus an error number that a query can throw on purpose.</summary>
    private StockFlowDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseSqlServer(
                database.ConnectionString,
                sql => sql.EnableRetryOnFailure(maxRetryCount: 2, TimeSpan.FromMilliseconds(50), errorNumbersToAdd: [FakeTransientError]))
            .Options,
            TestCompanies.TenantOf(TestCompanies.First));

    /// <summary>Counts its own executions in a table, fails on the first one and answers the count after that.</summary>
    private static string FailOnce(string table, int errorNumber) =>
        $"""
        INSERT INTO [{table}] DEFAULT VALUES;
        IF (SELECT COUNT(*) FROM [{table}]) = 1 THROW {errorNumber}, 'Failed on purpose.', 1;
        SELECT COUNT(*) FROM [{table}] WHERE @TenantId IS NOT NULL;
        """;

    private static async Task<string> CreateAttemptsTableAsync(StockFlowDbContext context)
    {
        var table = $"Attempts-{Guid.NewGuid():N}";
        var sql = $"CREATE TABLE [{table}] (Id int IDENTITY PRIMARY KEY)";
        await context.Database.ExecuteSqlRawAsync(sql, Ct);
        return table;
    }

    [Fact]
    public async Task QueryWithDapper_AfterATransientError_ShouldRetry()
    {
        await using var context = CreateContext();
        var table = await CreateAttemptsTableAsync(context);

        var attempts = await context.QueryWithDapperAsync<int>(FailOnce(table, FakeTransientError), parameters: null, Ct);

        attempts.ShouldHaveSingleItem().ShouldBe(2);
    }

    [Fact]
    public async Task QueryWithDapper_AfterAnyOtherError_ShouldNotRetry()
    {
        await using var context = CreateContext();
        var table = await CreateAttemptsTableAsync(context);

        var exception = await Should.ThrowAsync<SqlException>(
            () => context.QueryWithDapperAsync<int>(FailOnce(table, 50_002), parameters: null, Ct));

        exception.Number.ShouldBe(50_002);
    }

    // Dapper does not know the filter by company of EF Core.
    [Fact]
    public async Task QueryWithDapper_WithoutTheCompanyInTheSql_ShouldBeRefused()
    {
        await using var context = CreateContext();

        var exception = await Should.ThrowAsync<InvalidOperationException>(
            () => context.QueryWithDapperAsync<int>("SELECT COUNT(*) FROM Products", parameters: null, Ct));

        exception.Message.ShouldContain("@TenantId");
    }

    [Fact]
    public async Task QueryWithDapper_WithoutACompanyInTheScope_ShouldFail()
    {
        await using var context = new StockFlowDbContext(
            new DbContextOptionsBuilder<StockFlowDbContext>().UseSqlServer(database.ConnectionString).Options, new TenantContext());

        await Should.ThrowAsync<InvalidOperationException>(
            () => context.QueryWithDapperAsync<int>("SELECT COUNT(*) FROM Products WHERE TenantId = @TenantId", parameters: null, Ct));
    }
}
