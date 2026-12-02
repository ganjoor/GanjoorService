using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RMuseum.Migrations
{
    /// <inheritdoc />
    public partial class AddPoemTypedPlainText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PlainTextFreeVerse",
                table: "GanjoorPoems",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlainTextProse",
                table: "GanjoorPoems",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlainTextTraditionalVerse",
                table: "GanjoorPoems",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PlainTextFreeVerse",
                table: "GanjoorPoems");

            migrationBuilder.DropColumn(
                name: "PlainTextProse",
                table: "GanjoorPoems");

            migrationBuilder.DropColumn(
                name: "PlainTextTraditionalVerse",
                table: "GanjoorPoems");
        }
    }
}
