using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class MakeSystemAdminUniversityOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "university_id",
                table: "app_user",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.Sql("UPDATE app_user SET university_id = NULL WHERE role = 'Admin';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_app_user_admin_university",
                table: "app_user",
                sql: "(role = 'Admin' AND university_id IS NULL) OR (role <> 'Admin' AND university_id IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_app_user_admin_university",
                table: "app_user");

            migrationBuilder.Sql("UPDATE app_user SET university_id = (SELECT university_id FROM university ORDER BY university_id LIMIT 1) WHERE role = 'Admin';");

            migrationBuilder.AlterColumn<Guid>(
                name: "university_id",
                table: "app_user",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
