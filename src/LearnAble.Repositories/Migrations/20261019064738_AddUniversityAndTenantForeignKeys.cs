using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddUniversityAndTenantForeignKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "university_id",
                table: "subject",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.AddColumn<Guid>(
                name: "university_id",
                table: "semester",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.AddColumn<Guid>(
                name: "university_id",
                table: "department",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.AddColumn<Guid>(
                name: "university_id",
                table: "app_user",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.CreateTable(
                name: "university",
                columns: table => new
                {
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    short_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    contact_email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    website = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    subdomain = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                    email_domain = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    timezone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "Asia/Ho_Chi_Minh"),
                    logo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    primary_color = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Active"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_university", x => x.university_id);
                });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("11111111-0000-0000-0000-000000000001"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000001"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000002"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000003"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000004"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000005"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000006"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000007"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000008"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000009"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000010"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000011"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000001"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000002"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000003"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000004"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000005"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000006"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000007"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000008"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000009"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000010"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000011"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000001"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000002"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000003"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000004"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000005"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000006"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000007"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000008"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000009"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000010"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "department",
                keyColumn: "department_id",
                keyValue: new Guid("44444444-0000-0000-0000-000000000011"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000001"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000002"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000003"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000004"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000005"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000006"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000007"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000008"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000009"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000010"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "semester",
                keyColumn: "semester_id",
                keyValue: new Guid("dddddddd-0000-0000-0000-000000000011"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000001"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000002"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000003"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000004"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000005"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000006"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000007"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000008"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000009"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000010"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000011"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000012"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000013"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000014"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000015"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000016"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000017"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000018"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000019"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000020"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000021"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000022"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000023"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000024"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000025"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000026"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000027"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000028"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000029"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000030"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000031"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000032"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000033"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000034"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000035"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000036"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000037"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000038"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000039"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000040"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000041"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000042"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000043"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000044"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000045"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000046"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000047"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000048"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000049"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000050"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000051"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000052"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000053"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000054"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000055"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000056"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000057"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000058"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000059"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000060"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000061"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000062"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000063"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "subject",
                keyColumn: "subject_id",
                keyValue: new Guid("aaaaaaaa-0000-0000-0000-000000000064"),
                column: "university_id",
                value: new Guid("10101010-0000-0000-0000-000000000001"));

            migrationBuilder.InsertData(
                table: "university",
                columns: new[] { "university_id", "address", "code", "contact_email", "created_at", "email_domain", "logo_url", "name", "name_en", "phone", "primary_color", "short_name", "subdomain", "timezone", "updated_at", "website" },
                values: new object[,]
                {
                    { new Guid("10101010-0000-0000-0000-000000000001"), "Hoa Lac Hi-Tech Park, Hanoi, Vietnam", "FPTU", "contact@fpt.edu.vn", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "fpt.edu.vn", "https://daihoc.fpt.edu.vn/logo.png", "FPT University", "FPT University", "024 7300 1866", "#F37021", "FPTU", "fpt", "Asia/Ho_Chi_Minh", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "https://daihoc.fpt.edu.vn" },
                    { new Guid("10101010-0000-0000-0000-000000000002"), "Xuan Thuy, Cau Giay, Hanoi, Vietnam", "VNU", "contact@vnu.edu.vn", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "vnu.edu.vn", null, "Vietnam National University, Hanoi", "Vietnam National University, Hanoi", "024 3754 7670", "#00539B", "VNU", "vnu", "Asia/Ho_Chi_Minh", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "https://vnu.edu.vn" },
                    { new Guid("10101010-0000-0000-0000-000000000003"), "268 Ly Thuong Kiet, Ho Chi Minh City, Vietnam", "HCMUT", "contact@hcmut.edu.vn", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "hcmut.edu.vn", null, "Ho Chi Minh City University of Technology", "Ho Chi Minh City University of Technology", "028 3864 7256", "#004B8D", "HCMUT", "hcmut", "Asia/Ho_Chi_Minh", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "https://hcmut.edu.vn" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_subject_university_id",
                table: "subject",
                column: "university_id");

            migrationBuilder.CreateIndex(
                name: "IX_semester_university_id",
                table: "semester",
                column: "university_id");

            migrationBuilder.CreateIndex(
                name: "IX_department_university_id",
                table: "department",
                column: "university_id");

            migrationBuilder.CreateIndex(
                name: "IX_app_user_university_id",
                table: "app_user",
                column: "university_id");

            migrationBuilder.CreateIndex(
                name: "IX_university_code",
                table: "university",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_university_email_domain",
                table: "university",
                column: "email_domain",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_university_subdomain",
                table: "university",
                column: "subdomain",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_app_user_university_university_id",
                table: "app_user",
                column: "university_id",
                principalTable: "university",
                principalColumn: "university_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_department_university_university_id",
                table: "department",
                column: "university_id",
                principalTable: "university",
                principalColumn: "university_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_semester_university_university_id",
                table: "semester",
                column: "university_id",
                principalTable: "university",
                principalColumn: "university_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_subject_university_university_id",
                table: "subject",
                column: "university_id",
                principalTable: "university",
                principalColumn: "university_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_app_user_university_university_id",
                table: "app_user");

            migrationBuilder.DropForeignKey(
                name: "FK_department_university_university_id",
                table: "department");

            migrationBuilder.DropForeignKey(
                name: "FK_semester_university_university_id",
                table: "semester");

            migrationBuilder.DropForeignKey(
                name: "FK_subject_university_university_id",
                table: "subject");

            migrationBuilder.DropTable(
                name: "university");

            migrationBuilder.DropIndex(
                name: "IX_subject_university_id",
                table: "subject");

            migrationBuilder.DropIndex(
                name: "IX_semester_university_id",
                table: "semester");

            migrationBuilder.DropIndex(
                name: "IX_department_university_id",
                table: "department");

            migrationBuilder.DropIndex(
                name: "IX_app_user_university_id",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "university_id",
                table: "subject");

            migrationBuilder.DropColumn(
                name: "university_id",
                table: "semester");

            migrationBuilder.DropColumn(
                name: "university_id",
                table: "department");

            migrationBuilder.DropColumn(
                name: "university_id",
                table: "app_user");
        }
    }
}
