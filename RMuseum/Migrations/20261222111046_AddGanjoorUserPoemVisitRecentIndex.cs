using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RMuseum.Migrations
{
    /// <inheritdoc />
    public partial class AddGanjoorUserPoemVisitRecentIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_GanjoorUserPoemVisits_UserId_DateTime_Id",
                table: "GanjoorUserPoemVisits",
                columns: new[] { "UserId", "DateTime", "Id" })
                .Annotation("SqlServer:Include", new[] { "PoemId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GanjoorUserPoemVisits_UserId_DateTime_Id",
                table: "GanjoorUserPoemVisits");
        }
    }
}
