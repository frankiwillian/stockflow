using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.HealthChecks;

/// <summary>
/// Test query for the EF Core health check. It opens a plain connection with a short connect
/// timeout: the default check goes through the retrying execution strategy and the 15 s
/// connect timeout, which can keep /health waiting for tens of seconds.
/// </summary>
internal static class SqlServerHealthCheck
{
    private const int ConnectTimeoutSeconds = 2;

    public static async Task<bool> CanConnectAsync(StockFlowDbContext context, CancellationToken cancellationToken)
    {
        var builder = new SqlConnectionStringBuilder(context.Database.GetConnectionString())
        {
            ConnectTimeout = ConnectTimeoutSeconds,
            ConnectRetryCount = 0,
        };

        try
        {
            await using var connection = new SqlConnection(builder.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            return true;
        }
        catch (SqlException)
        {
            return false;
        }
    }
}
