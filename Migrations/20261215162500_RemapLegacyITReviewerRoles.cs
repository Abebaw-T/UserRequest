using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UserRequest.Data;

namespace UserRequest.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261215162500_RemapLegacyITReviewerRoles")]
    public partial class RemapLegacyITReviewerRoles : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE `Users` SET `SystemRole` = 'HOIT_MB' WHERE `SystemRole` = 'IT_MB';");
            migrationBuilder.Sql(
                "UPDATE `Users` SET `SystemRole` = 'HOIT_CBS' WHERE `SystemRole` = 'IT_CBS';");
            migrationBuilder.Sql(
                "UPDATE `Requests` SET `CurrentLevel` = 'HOIT_SYS' WHERE `CurrentLevel` IN ('IT_MB', 'IT_CBS');");
            migrationBuilder.Sql(
                "UPDATE `RequestHistories` SET `ActionLevel` = 'HOIT_SYS' WHERE `ActionLevel` IN ('IT_MB', 'IT_CBS');");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new InvalidOperationException(
                "Role remapping is irreversible. Restore a database backup to return to the legacy roles.");
        }
    }
}
