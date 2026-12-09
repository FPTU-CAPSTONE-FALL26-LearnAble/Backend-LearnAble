using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddSingleLoginSession : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SessionId",
                table: "RefreshTokens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "active_session_id",
                table: "app_user",
                type: "uuid",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("11111111-0000-0000-0000-000000000001"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000001"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000002"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000003"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000004"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000005"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000006"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000007"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000008"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000009"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000010"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000011"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000001"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000002"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000003"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000004"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000005"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000006"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000007"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000008"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000009"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000010"),
                column: "active_session_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000011"),
                column: "active_session_id",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SessionId",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "active_session_id",
                table: "app_user");
        }
    }
}
