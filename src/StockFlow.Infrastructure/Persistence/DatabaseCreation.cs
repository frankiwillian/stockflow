using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace StockFlow.Infrastructure.Persistence;

/// <summary>
/// Creates the database before the migrations of EF Core do it. EF turns READ_COMMITTED_SNAPSHOT on right after creating
/// it and waits to be alone there, which never happens when the Worker connects in between.
/// </summary>
internal static class DatabaseCreation
{
    // ROLLBACK IMMEDIATE disconnects the others instead of waiting for them. The system databases (up to 4) do not accept the change.
    private const string Sql = """
        DECLARE @sql nvarchar(max);

        IF DB_ID(@name) IS NULL
        BEGIN
            SET @sql = N'CREATE DATABASE ' + QUOTENAME(@name);
            EXEC (@sql);
        END;

        IF EXISTS (SELECT 1 FROM sys.databases WHERE name = @name AND database_id > 4 AND is_read_committed_snapshot_on = 0)
        BEGIN
            SET @sql = N'ALTER DATABASE ' + QUOTENAME(@name) + N' SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE';
            EXEC (@sql);
        END;
        """;

    public static async Task CreateDatabaseIfMissingAsync(this StockFlowDbContext context, CancellationToken cancellationToken)
    {
        var target = new SqlConnectionStringBuilder(context.Database.GetConnectionString());
        if (string.IsNullOrEmpty(target.InitialCatalog) || !string.IsNullOrEmpty(target.AttachDBFilename))
        {
            return; // The default database of the user, which exists, or a file that only EF knows how to attach.
        }

        var server = new SqlConnectionStringBuilder(target.ConnectionString) { InitialCatalog = "master", Pooling = false };

        // The same retries as EF, for a server that is still starting. Every step can be repeated.
        await context.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                await using var connection = new SqlConnection(server.ConnectionString);
                await connection.OpenAsync(token);
                await using var command = new SqlCommand(Sql, connection) { CommandTimeout = 60 };
                command.Parameters.AddWithValue("@name", target.InitialCatalog);
                await command.ExecuteNonQueryAsync(token);
            },
            cancellationToken);
    }
}
