using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Api.Auth;
using StockFlow.Application.Common;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.IntegrationTests.Persistence;

/// <summary>Two companies that every test database has. A test that says nothing about companies works in the first.</summary>
public static class TestCompanies
{
    /// <summary>Also the company of the test users that the Api creates in Development.</summary>
    public static readonly Guid First = new("0193a000-0000-7000-8000-0000000000a1");

    public static readonly Guid Second = new("0193a000-0000-7000-8000-0000000000b2");

    public static StockFlowDbContext CreateContext(string connectionString, Guid? companyId = null) =>
        new(new DbContextOptionsBuilder<StockFlowDbContext>().UseSqlServer(connectionString).Options, TenantOf(companyId ?? First));

    public static TenantContext TenantOf(Guid companyId)
    {
        var tenant = new TenantContext();
        tenant.Set(companyId);
        return tenant;
    }

    /// <summary>A scope that works for the company, like a request or a message.</summary>
    public static AsyncServiceScope CreateCompanyScope(this IServiceProvider services, Guid? companyId = null)
    {
        var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Set(companyId ?? First);
        return scope;
    }

    public static async Task CreateAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Companies (Id, Name, CreatedAt, LastSalesOrderNumber)
            VALUES (@First, @FirstName, SYSUTCDATETIME(), 0), (@Second, @SecondName, SYSUTCDATETIME(), 0)
            """;
        command.Parameters.AddWithValue("@First", First);
        command.Parameters.AddWithValue("@FirstName", InitialUsers.FirstTestCompany);
        command.Parameters.AddWithValue("@Second", Second);
        command.Parameters.AddWithValue("@SecondName", InitialUsers.SecondTestCompany);
        await command.ExecuteNonQueryAsync();
    }
}
