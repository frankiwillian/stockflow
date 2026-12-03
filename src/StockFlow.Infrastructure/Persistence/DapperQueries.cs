using Dapper;
using Microsoft.EntityFrameworkCore;

namespace StockFlow.Infrastructure.Persistence;

/// <summary>Reads with Dapper on the connection of the DbContext (ADR 0005).</summary>
internal static class DapperQueries
{
    private const string TenantParameter = "@" + TenantOwnership.TenantId;

    /// <summary>
    /// Runs a query with the connection string and the retry policy already set for EF Core.
    /// The query can run more than once, so it must only read. Not for use inside a transaction of the DbContext.
    /// The filter by company of EF Core does not reach it, so the query must filter every table by <c>@TenantId</c>,
    /// which is always filled in with the company in the scope.
    /// </summary>
    /// <exception cref="InvalidOperationException">The query does not use <c>@TenantId</c>, or the scope has no company.</exception>
    public static Task<IReadOnlyList<T>> QueryWithDapperAsync<T>(
        this StockFlowDbContext context,
        string sql,
        object? parameters,
        CancellationToken cancellationToken)
    {
        if (!sql.Contains(TenantParameter, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The query must filter by {TenantParameter}, or it reads the data of every company.");
        }

        var allParameters = new DynamicParameters(parameters);
        allParameters.Add(TenantParameter, context.TenantId);

        return context.Database.CreateExecutionStrategy().ExecuteAsync<IReadOnlyList<T>>(
            async token =>
            {
                // Dapper opens the connection and closes it again, so every attempt starts clean.
                var rows = await context.Database.GetDbConnection()
                    .QueryAsync<T>(new CommandDefinition(sql, allParameters, cancellationToken: token));
                return rows.AsList();
            },
            cancellationToken);
    }
}
