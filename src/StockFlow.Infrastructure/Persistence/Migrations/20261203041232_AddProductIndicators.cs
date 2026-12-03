using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductIndicators : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseSuggestions_Products_ProductId",
                table: "PurchaseSuggestions");

            migrationBuilder.CreateTable(
                name: "ProductIndicators",
                columns: table => new
                {
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AverageDailyDemand = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    DemandStandardDeviation = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    DemandSource = table.Column<byte>(type: "tinyint", nullable: false),
                    SafetyStock = table.Column<int>(type: "int", nullable: false),
                    ReorderPoint = table.Column<int>(type: "int", nullable: false),
                    EconomicOrderQuantity = table.Column<int>(type: "int", nullable: false),
                    AbcClass = table.Column<byte>(type: "tinyint", nullable: false),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductIndicators", x => x.ProductId);
                    table.ForeignKey(
                        name: "FK_ProductIndicators_Companies_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductIndicators_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductIndicators_TenantId",
                table: "ProductIndicators",
                column: "TenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseSuggestions_Products_ProductId",
                table: "PurchaseSuggestions",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseSuggestions_Products_ProductId",
                table: "PurchaseSuggestions");

            migrationBuilder.DropTable(
                name: "ProductIndicators");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseSuggestions_Products_ProductId",
                table: "PurchaseSuggestions",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
