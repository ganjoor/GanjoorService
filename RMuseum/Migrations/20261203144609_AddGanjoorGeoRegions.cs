using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RMuseum.Migrations
{
    /// <inheritdoc />
    public partial class AddGanjoorGeoRegions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RegionId",
                table: "GanjoorGeoLocations",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GanjoorGeoRegions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ParentId = table.Column<int>(type: "int", nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GanjoorGeoRegions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GanjoorGeoRegions_GanjoorGeoRegions_ParentId",
                        column: x => x.ParentId,
                        principalTable: "GanjoorGeoRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GanjoorGeoLocations_RegionId",
                table: "GanjoorGeoLocations",
                column: "RegionId");

            migrationBuilder.CreateIndex(
                name: "IX_GanjoorGeoRegions_ParentId",
                table: "GanjoorGeoRegions",
                column: "ParentId");

            migrationBuilder.AddForeignKey(
                name: "FK_GanjoorGeoLocations_GanjoorGeoRegions_RegionId",
                table: "GanjoorGeoLocations",
                column: "RegionId",
                principalTable: "GanjoorGeoRegions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GanjoorGeoLocations_GanjoorGeoRegions_RegionId",
                table: "GanjoorGeoLocations");

            migrationBuilder.DropTable(
                name: "GanjoorGeoRegions");

            migrationBuilder.DropIndex(
                name: "IX_GanjoorGeoLocations_RegionId",
                table: "GanjoorGeoLocations");

            migrationBuilder.DropColumn(
                name: "RegionId",
                table: "GanjoorGeoLocations");
        }
    }
}
