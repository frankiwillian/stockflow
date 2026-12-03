using Hangfire.SqlServer;
using Microsoft.EntityFrameworkCore.Migrations;
using StockFlow.Infrastructure.Jobs;

#nullable disable

namespace StockFlow.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The tables of Hangfire (ADR 0011), with the script that comes in its package. It only creates what is missing,
    /// so a version of Hangfire with a newer schema needs another migration like this one.
    /// </summary>
    public partial class AddJobStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql(SqlServerObjectsInstaller.GetInstallScript(
                JobsServiceCollectionExtensions.SchemaName, enableHeavyMigrations: true));

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql(
                $"""
                DECLARE @drop nvarchar(max) = N'';
                SELECT @drop += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(OBJECT_NAME(parent_object_id))
                    + N' DROP CONSTRAINT ' + QUOTENAME(name) + N';'
                FROM sys.foreign_keys WHERE schema_id = SCHEMA_ID(N'{JobsServiceCollectionExtensions.SchemaName}');
                SELECT @drop += N'DROP TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N';'
                FROM sys.tables WHERE schema_id = SCHEMA_ID(N'{JobsServiceCollectionExtensions.SchemaName}');
                EXEC (@drop);
                DROP SCHEMA [{JobsServiceCollectionExtensions.SchemaName}];
                """);
    }
}
