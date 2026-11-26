using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Logistics.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProductSheetsPallet : Migration
    {
        /// <summary>
        /// Fișa trece de la măsurile unei bucăți la paletul plin. Valorile de dinainte nu se pot
        /// transforma (ale bucății nu dau paletul), deci coloanele lor se șterg, nu se redenumesc.
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var column in new[] { "length", "width", "height", "weight" })
            {
                migrationBuilder.DropColumn(name: column, table: "product_sheets");
            }

            foreach (var column in new[] { "pallet_length", "pallet_width", "pallet_height" })
            {
                migrationBuilder.AddColumn<int>(name: column, table: "product_sheets", type: "integer", nullable: true);
            }

            migrationBuilder.AddColumn<decimal>(name: "pallet_weight", table: "product_sheets", type: "numeric(14,3)", precision: 14, scale: 3, nullable: true);
            migrationBuilder.AddColumn<bool>(name: "stackable", table: "product_sheets", type: "boolean", nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var column in new[] { "pallet_length", "pallet_width", "pallet_height", "pallet_weight", "stackable" })
            {
                migrationBuilder.DropColumn(name: column, table: "product_sheets");
            }

            foreach (var column in new[] { "length", "width", "height" })
            {
                migrationBuilder.AddColumn<int>(name: column, table: "product_sheets", type: "integer", nullable: true);
            }

            migrationBuilder.AddColumn<decimal>(name: "weight", table: "product_sheets", type: "numeric(14,3)", precision: 14, scale: 3, nullable: true);
        }
    }
}
