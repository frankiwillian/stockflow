using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StockFlow.Api.Auth;

namespace StockFlow.IntegrationTests.Persistence;

/// <summary>A database from before there were companies keeps everything, in one company.</summary>
public class AddCompaniesMigrationTests(SqlServerFixture server)
{
    private const string Before = "AddUsers";

    private static readonly string[] OwnedTables =
        ["Products", "StockItems", "StockMovements", "SalesOrders", "PurchaseSuggestions", "OutboxMessages"];

    private readonly string _connectionString = new SqlConnectionStringBuilder(server.ConnectionString)
    {
        InitialCatalog = $"StockFlow-{Guid.NewGuid():N}",
    }.ConnectionString;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task MigrateAsync(string? target = null)
    {
        await using var context = TestCompanies.CreateContext(_connectionString);
        await context.GetService<IMigrator>().MigrateAsync(target, Ct);
    }

    private async Task<List<T>> QueryAsync<T>(string sql)
    {
        await using var context = TestCompanies.CreateContext(_connectionString);
        return await context.Database.SqlQueryRaw<T>(sql).ToListAsync(Ct);
    }

    private async Task GivenDataFromBeforeAsync()
    {
        await MigrateAsync(Before);
        await using var context = TestCompanies.CreateContext(_connectionString);
        await context.Database.ExecuteSqlRawAsync(
            """
            DECLARE @product uniqueidentifier = NEWID(), @item uniqueidentifier = NEWID(), @now datetimeoffset = SYSDATETIMEOFFSET();
            INSERT INTO Products (Id, Sku, Name, UnitCost, LeadTimeDays, ServiceLevelPercentage, PackMultiple)
            VALUES (@product, 'OLD-1', 'Parafuso', 1.25, 7, 95, 1);
            INSERT INTO StockItems (Id, ProductId, OnHand, Reserved) VALUES (@item, @product, 10, 0);
            INSERT INTO StockMovements (Id, StockItemId, ProductId, [Type], Quantity, BalanceAfter, OccurredAt, [User])
            VALUES (NEWID(), @item, @product, 1, 10, 10, @now, 'operador');
            INSERT INTO SalesOrders (Id, Number, CustomerName, Status, CreatedAt, CreatedBy, StatusChangedAt, StatusChangedBy)
            VALUES (NEWID(), 7, 'Loja', 2, @now, 'operador', @now, 'operador');
            INSERT INTO PurchaseSuggestions (Id, ProductId, Quantity, Available, ReorderPoint, Status, CreatedAt)
            VALUES (NEWID(), @product, 5, 1, 4, 1, @now);
            INSERT INTO OutboxMessages (EventId, EventType, Payload, OccurredAt) VALUES (NEWID(), 'test', '{{}}', @now);
            INSERT INTO Users (Id, UserName, Role, PasswordHash, CreatedAt) VALUES (NEWID(), 'operador', 1, 'hash', @now);
            """,
            Ct);
    }

    [Fact]
    public async Task ExistingData_ShouldGoToTheFirstCompanyAndKeepTheOrderNumbers()
    {
        await GivenDataFromBeforeAsync();

        await MigrateAsync();

        // The name that the Api gives to the first company of the test users, who then find this data.
        (await QueryAsync<string>("SELECT Name AS [Value] FROM Companies")).ShouldBe([InitialUsers.FirstTestCompany]);
        var company = (await QueryAsync<Guid>("SELECT Id AS [Value] FROM Companies")).Single();
        foreach (var table in OwnedTables)
        {
            (await QueryAsync<Guid>($"SELECT TenantId AS [Value] FROM {table}")).ShouldBe([company], table);
        }

        (await QueryAsync<Guid>("SELECT CompanyId AS [Value] FROM Users")).ShouldBe([company]);
        (await QueryAsync<int>("SELECT LastSalesOrderNumber AS [Value] FROM Companies")).ShouldBe([7]);
    }

    [Fact]
    public async Task EmptyDatabase_ShouldHaveNoCompany()
    {
        await MigrateAsync();

        (await QueryAsync<Guid>("SELECT Id AS [Value] FROM Companies")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Undoing_ShouldContinueTheOrderNumbers()
    {
        await GivenDataFromBeforeAsync();
        await MigrateAsync();

        await MigrateAsync(Before);

        (await QueryAsync<int>("SELECT NEXT VALUE FOR SalesOrderNumbers AS [Value]")).ShouldBe([8]);
    }
}
