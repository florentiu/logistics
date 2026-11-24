using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Logistics.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class StockLots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_stock_location_product_code_since",
                table: "stock");

            migrationBuilder.AddColumn<string>(
                name: "batch",
                table: "stock_moves",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateOnly>(
                name: "expires",
                table: "stock_moves",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "batch",
                table: "stock",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateOnly>(
                name: "expires",
                table: "stock",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "batches",
                table: "arrival_lines",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_location_product_code_since_batch_expires",
                table: "stock",
                columns: new[] { "location", "product_code", "since", "batch", "expires" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_stock_location_product_code_since_batch_expires",
                table: "stock");

            migrationBuilder.DropColumn(
                name: "batch",
                table: "stock_moves");

            migrationBuilder.DropColumn(
                name: "expires",
                table: "stock_moves");

            migrationBuilder.DropColumn(
                name: "batch",
                table: "stock");

            migrationBuilder.DropColumn(
                name: "expires",
                table: "stock");

            migrationBuilder.DropColumn(
                name: "batches",
                table: "arrival_lines");

            migrationBuilder.CreateIndex(
                name: "IX_stock_location_product_code_since",
                table: "stock",
                columns: new[] { "location", "product_code", "since" },
                unique: true);
        }
    }
}
