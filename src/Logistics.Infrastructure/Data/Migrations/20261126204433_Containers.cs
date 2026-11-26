using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Logistics.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Containers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "containers",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    number = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    added_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    added_by = table.Column<string>(type: "text", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    source = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    source_since = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    line_code = table.Column<string>(type: "text", nullable: true),
                    line_name = table.Column<string>(type: "text", nullable: true),
                    origin_code = table.Column<string>(type: "text", nullable: true),
                    origin_name = table.Column<string>(type: "text", nullable: true),
                    origin_lat = table.Column<double>(type: "double precision", nullable: true),
                    origin_lng = table.Column<double>(type: "double precision", nullable: true),
                    destination_code = table.Column<string>(type: "text", nullable: true),
                    destination_name = table.Column<string>(type: "text", nullable: true),
                    destination_lat = table.Column<double>(type: "double precision", nullable: true),
                    destination_lng = table.Column<double>(type: "double precision", nullable: true),
                    eta = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ata = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    delivered_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_result = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    problem = table.Column<string>(type: "text", nullable: false),
                    checked_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ask_again_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_containers", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "container_events",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    container_id = table.Column<long>(type: "bigint", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    actual = table.Column<bool>(type: "boolean", nullable: false),
                    port_code = table.Column<string>(type: "text", nullable: true),
                    port_name = table.Column<string>(type: "text", nullable: true),
                    port_lat = table.Column<double>(type: "double precision", nullable: true),
                    port_lng = table.Column<double>(type: "double precision", nullable: true),
                    vessel_name = table.Column<string>(type: "text", nullable: true),
                    vessel_imo = table.Column<string>(type: "text", nullable: true),
                    voyage = table.Column<string>(type: "text", nullable: true),
                    description = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_container_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_container_events_containers_container_id",
                        column: x => x.container_id,
                        principalTable: "containers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_container_events_container_id_position",
                table: "container_events",
                columns: new[] { "container_id", "position" });

            migrationBuilder.CreateIndex(
                name: "IX_containers_number",
                table: "containers",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_containers_source_source_since",
                table: "containers",
                columns: new[] { "source", "source_since" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "container_events");

            migrationBuilder.DropTable(
                name: "containers");
        }
    }
}
