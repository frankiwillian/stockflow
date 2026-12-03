using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanies : Migration
    {
        // The name of the first test company of Development, so its test users find the data from before.
        private const string FirstCompany =
            """
            INSERT INTO Companies (Id, Name, CreatedAt, LastSalesOrderNumber)
            SELECT '0193a000-0000-7000-8000-000000000001', N'Empresa 1', SYSUTCDATETIME(), (SELECT COALESCE(MAX(Number), 0) FROM SalesOrders)
            WHERE EXISTS (SELECT 1 FROM Products) OR EXISTS (SELECT 1 FROM Users) OR EXISTS (SELECT 1 FROM OutboxMessages)
            """;

        // An empty database gets no company: the first user brings one.
        private static void GiveAnOwnerToTheExistingData(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(FirstCompany);

            foreach (var table in new[] { "Products", "StockItems", "StockMovements", "SalesOrders", "PurchaseSuggestions", "OutboxMessages" })
            {
                // EXEC, because a script runs it in the batch that creates the column.
                migrationBuilder.Sql($"EXEC(N'UPDATE {table} SET TenantId = (SELECT Id FROM Companies)')");
            }

            migrationBuilder.Sql("EXEC(N'UPDATE Users SET CompanyId = (SELECT Id FROM Companies)')");
        }

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovements_StockItemId_OccurredAt",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_Type_OccurredAt",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_Number",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_Status",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_Products_Sku",
                table: "Products");

            migrationBuilder.DropSequence(
                name: "SalesOrderNumbers");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Users",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "StockItems",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SalesOrders",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "PurchaseSuggestions",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Products",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "OutboxMessages",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "Companies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastSalesOrderNumber = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Companies", x => x.Id);
                });

            GiveAnOwnerToTheExistingData(migrationBuilder);

            migrationBuilder.CreateIndex(
                name: "IX_Users_CompanyId",
                table: "Users",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_StockItemId_OccurredAt",
                table: "StockMovements",
                columns: new[] { "StockItemId", "OccurredAt" })
                .Annotation("SqlServer:Include", new[] { "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_TenantId_Type_OccurredAt",
                table: "StockMovements",
                columns: new[] { "TenantId", "Type", "OccurredAt" })
                .Annotation("SqlServer:Include", new[] { "ProductId", "Quantity" });

            migrationBuilder.CreateIndex(
                name: "IX_StockItems_TenantId",
                table: "StockItems",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantId_Number",
                table: "SalesOrders",
                columns: new[] { "TenantId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_TenantId_Status",
                table: "SalesOrders",
                columns: new[] { "TenantId", "Status" },
                filter: "[Status] IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseSuggestions_TenantId_CreatedAt",
                table: "PurchaseSuggestions",
                columns: new[] { "TenantId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_TenantId_Sku",
                table: "Products",
                columns: new[] { "TenantId", "Sku" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Companies_Name",
                table: "Companies",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Companies_TenantId",
                table: "Products",
                column: "TenantId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseSuggestions_Companies_TenantId",
                table: "PurchaseSuggestions",
                column: "TenantId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Companies_TenantId",
                table: "SalesOrders",
                column: "TenantId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockItems_Companies_TenantId",
                table: "StockItems",
                column: "TenantId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_Companies_TenantId",
                table: "StockMovements",
                column: "TenantId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Companies_CompanyId",
                table: "Users",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // They may share SKUs and order numbers, and their data would be mixed.
            migrationBuilder.Sql(
                """
                IF (SELECT COUNT(*) FROM Companies) > 1
                    THROW 50000, 'There is more than one company, so this migration cannot be undone.', 1;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Companies_TenantId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseSuggestions_Companies_TenantId",
                table: "PurchaseSuggestions");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Companies_TenantId",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_StockItems_Companies_TenantId",
                table: "StockItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_Companies_TenantId",
                table: "StockMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Companies_CompanyId",
                table: "Users");

            migrationBuilder.DropTable(
                name: "Companies");

            migrationBuilder.DropIndex(
                name: "IX_Users_CompanyId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_StockItemId_OccurredAt",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_TenantId_Type_OccurredAt",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockItems_TenantId",
                table: "StockItems");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantId_Number",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_TenantId_Status",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseSuggestions_TenantId_CreatedAt",
                table: "PurchaseSuggestions");

            migrationBuilder.DropIndex(
                name: "IX_Products_TenantId_Sku",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "StockItems");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "PurchaseSuggestions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "OutboxMessages");

            migrationBuilder.CreateSequence<int>(
                name: "SalesOrderNumbers");

            // The next order continues from the last one.
            migrationBuilder.Sql(
                """
                DECLARE @next nvarchar(11) = (SELECT COALESCE(MAX(Number), 0) + 1 FROM SalesOrders);
                EXEC(N'ALTER SEQUENCE SalesOrderNumbers RESTART WITH ' + @next);
                """);

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_StockItemId_OccurredAt",
                table: "StockMovements",
                columns: new[] { "StockItemId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_Type_OccurredAt",
                table: "StockMovements",
                columns: new[] { "Type", "OccurredAt" })
                .Annotation("SqlServer:Include", new[] { "ProductId", "Quantity" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_Number",
                table: "SalesOrders",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_Status",
                table: "SalesOrders",
                column: "Status",
                filter: "[Status] IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Sku",
                table: "Products",
                column: "Sku",
                unique: true);
        }
    }
}
