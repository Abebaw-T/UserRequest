using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UserRequest.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemTypeToRequest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SystemType",
                table: "Requests",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Requests_CurrentLevel_Status_BranchCode",
                table: "Requests",
                columns: new[] { "CurrentLevel", "Status", "BranchCode" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Requests_CurrentLevel_Status_BranchCode",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "SystemType",
                table: "Requests");
        }
    }
}
