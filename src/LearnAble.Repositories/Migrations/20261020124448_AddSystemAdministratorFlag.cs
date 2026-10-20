using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemAdministratorFlag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_super_admin",
                table: "app_user",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Preserve privileges only for accounts explicitly granted the old role.
            // Existing ordinary Admin accounts retain the new column's false default.
            migrationBuilder.Sql("UPDATE app_user SET role = 'Admin', is_super_admin = TRUE WHERE role = 'SuperAdmin';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_app_user_super_admin_role",
                table: "app_user",
                sql: "NOT is_super_admin OR role = 'Admin'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_app_user_super_admin_role",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "is_super_admin",
                table: "app_user");
        }
    }
}
