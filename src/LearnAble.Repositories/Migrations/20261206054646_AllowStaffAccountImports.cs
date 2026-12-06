using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AllowStaffAccountImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_account_import_role",
                table: "account_import_batch");

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_import_role",
                table: "account_import_batch",
                sql: "role IN ('Student','Lecturer','Examiner','Staff')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_account_import_role",
                table: "account_import_batch");

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_import_role",
                table: "account_import_batch",
                sql: "role IN ('Student','Lecturer','Examiner')");
        }
    }
}
