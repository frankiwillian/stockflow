using Dapper;
using Microsoft.EntityFrameworkCore;

namespace StockFlow.Infrastructure.Persistence;

/// <summary>Reads with Dapper on the connection of the DbContext (ADR 0005).</summary>
internal static class DapperQueries
{
    /// <summary>
    /// Runs a query with the connection string and the retry policy already set for EF Core.
    /// The query can run more than once, so it must only read. Not for use inside a transaction of the DbContext.
    /// </summary>
    public static Task<IReadOnlyList<T>> QueryWithDapperAsync<T>(
        this StockFlowDbContext context,
        string sql,
        object? parameters,
        CancellationToken cancellationToken) =>
        context.Database.CreateExecutionStrategy().ExecuteAsync<IReadOnlyList<T>>(
            async token =>
            {
                // Dapper opens the connection and closes it again, so every attempt starts clean.
                var rows = await context.Database.GetDbConnection()
                    .QueryAsync<T>(new CommandDefinition(sql, parameters, cancellationToken: token));
                return rows.AsList();
            },
            cancellationToken);
}
