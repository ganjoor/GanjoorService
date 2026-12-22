using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RMuseum.Migrations
{
    /// <inheritdoc />
    public partial class CacheGanjoorUserPinnedPageMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CatId",
                table: "GanjoorUserPinnedPages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CatType",
                table: "GanjoorUserPinnedPages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FullTitle",
                table: "GanjoorUserPinnedPages",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FullUrl",
                table: "GanjoorUserPinnedPages",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GanjoorPageType",
                table: "GanjoorUserPinnedPages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PoemId",
                table: "GanjoorUserPinnedPages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PoetId",
                table: "GanjoorUserPinnedPages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PoetImageUrl",
                table: "GanjoorUserPinnedPages",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PoetName",
                table: "GanjoorUserPinnedPages",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "GanjoorUserPinnedPages",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CatId",
                table: "GanjoorUserPinnedPages");

            migrationBuilder.DropColumn(
                name: "CatType",
                table: "GanjoorUserPinnedPages");

            migrationBuilder.DropColumn(
                name: "FullTitle",
                table: "GanjoorUserPinnedPages");

            migrationBuilder.DropColumn(
                name: "FullUrl",
                table: "GanjoorUserPinnedPages");

            migrationBuilder.DropColumn(
                name: "GanjoorPageType",
                table: "GanjoorUserPinnedPages");

            migrationBuilder.DropColumn(
                name: "PoemId",
                table: "GanjoorUserPinnedPages");

            migrationBuilder.DropColumn(
                name: "PoetId",
                table: "GanjoorUserPinnedPages");

            migrationBuilder.DropColumn(
                name: "PoetImageUrl",
                table: "GanjoorUserPinnedPages");

            migrationBuilder.DropColumn(
                name: "PoetName",
                table: "GanjoorUserPinnedPages");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "GanjoorUserPinnedPages");
        }
    }
}
