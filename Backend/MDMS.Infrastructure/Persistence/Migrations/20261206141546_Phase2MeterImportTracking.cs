using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MDMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase2MeterImportTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MeterId",
                table: "ImportRows",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImportRows_MeterId",
                table: "ImportRows",
                column: "MeterId");

            migrationBuilder.AddForeignKey(
                name: "FK_ImportRows_Meters_MeterId",
                table: "ImportRows",
                column: "MeterId",
                principalTable: "Meters",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ImportRows_Meters_MeterId",
                table: "ImportRows");

            migrationBuilder.DropIndex(
                name: "IX_ImportRows_MeterId",
                table: "ImportRows");

            migrationBuilder.DropColumn(
                name: "MeterId",
                table: "ImportRows");
        }
    }
}
