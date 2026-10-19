using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSyllabusAndSpecialization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_student_profile_specialization_specialization_id",
                table: "student_profile");

            migrationBuilder.DropForeignKey(
                name: "FK_topic_syllabus_syllabus_id",
                table: "topic");

            migrationBuilder.DropTable(
                name: "specialization");

            migrationBuilder.DropTable(
                name: "syllabus");

            migrationBuilder.DropIndex(
                name: "IX_topic_syllabus_id",
                table: "topic");

            migrationBuilder.DropIndex(
                name: "IX_student_profile_specialization_id",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "syllabus_id",
                table: "topic");

            migrationBuilder.DropColumn(
                name: "specialization_id",
                table: "student_profile");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "syllabus_id",
                table: "topic",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "specialization_id",
                table: "student_profile",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "specialization",
                columns: table => new
                {
                    specialization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    major_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    specialization_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    specialization_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_specialization", x => x.specialization_id);
                    table.ForeignKey(
                        name: "FK_specialization_major_major_id",
                        column: x => x.major_id,
                        principalTable: "major",
                        principalColumn: "major_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "syllabus",
                columns: table => new
                {
                    syllabus_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Lecturer"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    syllabus_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    syllabus_name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "1.0")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_syllabus", x => x.syllabus_id);
                    table.ForeignKey(
                        name: "FK_syllabus_app_user_created_by_author_role",
                        columns: x => new { x.created_by, x.author_role },
                        principalTable: "app_user",
                        principalColumns: new[] { "user_id", "role" },
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_syllabus_subject_subject_id",
                        column: x => x.subject_id,
                        principalTable: "subject",
                        principalColumn: "subject_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "specialization",
                columns: new[] { "specialization_id", "created_at", "description", "is_active", "major_id", "specialization_code", "specialization_name", "updated_at" },
                values: new object[,]
                {
                    { new Guid("66666666-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Web Application Development track", true, new Guid("55555555-0000-0000-0000-000000000001"), "SE_WEB", "Web Application Development", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Network Security track", true, new Guid("55555555-0000-0000-0000-000000000002"), "IT_NET", "Network Security", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Machine Learning Engineering track", true, new Guid("55555555-0000-0000-0000-000000000003"), "AI_ML", "Machine Learning Engineering", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Global Trade Management track", true, new Guid("55555555-0000-0000-0000-000000000004"), "IB_GTM", "Global Trade Management", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Brand Identity Design track", true, new Guid("55555555-0000-0000-0000-000000000005"), "GD_BID", "Brand Identity Design", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Video Production track", true, new Guid("55555555-0000-0000-0000-000000000006"), "MC_VID", "Video Production", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Big Data Analytics track", true, new Guid("55555555-0000-0000-0000-000000000007"), "DS_BDA", "Big Data Analytics", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Penetration Testing track", true, new Guid("55555555-0000-0000-0000-000000000008"), "CS_PEN", "Penetration Testing", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Human Resource Management track", true, new Guid("55555555-0000-0000-0000-000000000009"), "BA_HRM", "Human Resource Management", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Social Media Marketing track", true, new Guid("55555555-0000-0000-0000-000000000010"), "DM_SMM", "Social Media Marketing", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Translation & Interpretation track", true, new Guid("55555555-0000-0000-0000-000000000011"), "LA_TRI", "Translation & Interpretation", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000001"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000002"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000002"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000003"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000003"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000004"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000004"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000005"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000005"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000006"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000006"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000007"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000007"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000008"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000008"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000009"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000009"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000010"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000010"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "student_profile_id",
                keyValue: new Guid("99999999-0000-0000-0000-000000000011"),
                column: "specialization_id",
                value: new Guid("66666666-0000-0000-0000-000000000011"));

            migrationBuilder.InsertData(
                table: "syllabus",
                columns: new[] { "syllabus_id", "author_role", "created_at", "created_by", "is_active", "subject_id", "syllabus_code", "syllabus_name", "updated_at", "version" },
                values: new object[,]
                {
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000001"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000001"), "PRO192-SYL-V1", "Object-Oriented Programming Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000002"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000002"), "DBI202-SYL-V1", "Introduction to Databases Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000003"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000003"), "AIM301-SYL-V1", "Artificial Intelligence and Machine Learning Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000004"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000004"), "IBP301-SYL-V1", "International Business Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000005"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000005"), "GRA301-SYL-V1", "Graphic Design Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000006"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000006"), "MMC101-SYL-V1", "Introduction to Multimedia Communication Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000007"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000007"), "CSD201-SYL-V1", "Data Structures and Algorithms Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000008"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000008"), "NWC203-SYL-V1", "Computer Networks Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000009"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000009"), "MGM101-SYL-V1", "Management Principles Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000010"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000010"), "MKT101-SYL-V1", "Marketing Principles Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000011"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000011"), "ENG302-SYL-V1", "Advanced Academic English Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000012"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000012"), "PRF192-SYL-V1", "Programming Fundamentals Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000013"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000013"), "PRF101-SYL-V1", "Programming Fundamentals Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000014"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000014"), "MAD101-SYL-V1", "Discrete Mathematics Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000015"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000015"), "CEA201-SYL-V1", "Computer Organization and Architecture Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000016"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000016"), "OSG202-SYL-V1", "Operating Systems Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000017"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000017"), "SWE201c-SYL-V1", "Introduction to Software Engineering Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000018"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000018"), "SWR302-SYL-V1", "Software Testing Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000019"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000019"), "PRN211-SYL-V1", "Basic Cross-Platform Application Programming with .NET Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000020"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000020"), "PRN221-SYL-V1", ".NET Web API Development Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000021"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000021"), "PRN231-SYL-V1", ".NET Web Development Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000022"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000022"), "PRJ301-SYL-V1", "Java Web Application Development Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000023"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000023"), "PRJ311-SYL-V1", "Java Desktop Application Development Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000024"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000024"), "ITE302c-SYL-V1", "IT Ethics Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000025"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000025"), "SWE301-SYL-V1", "Software Requirement Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000026"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000026"), "AAL301-SYL-V1", "Advanced Algorithms Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000027"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000027"), "AIW301-SYL-V1", "Applied Artificial Intelligence Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000028"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000028"), "NWC204-SYL-V1", "Advanced Computer Networks Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000029"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000029"), "SWP391-SYL-V1", "Software Development Project Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000030"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000030"), "SWP490-SYL-V1", "Graduation Thesis Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" }
                });

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000001"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000002"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000002"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000003"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000003"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000004"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000004"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000005"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000005"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000006"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000006"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000007"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000007"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000008"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000008"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000009"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000009"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000010"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000010"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000011"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000011"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000012"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000012"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000013"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000013"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000014"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000014"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000015"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000015"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000016"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000016"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000017"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000017"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000018"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000018"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000019"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000019"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000020"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000020"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000021"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000021"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000022"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000022"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000023"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000023"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000024"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000024"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000025"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000025"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000026"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000026"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000027"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000027"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000028"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000028"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000029"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000029"));

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000030"),
                column: "syllabus_id",
                value: new Guid("bbbbbbbb-0000-0000-0000-000000000030"));

            migrationBuilder.CreateIndex(
                name: "IX_topic_syllabus_id",
                table: "topic",
                column: "syllabus_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_profile_specialization_id",
                table: "student_profile",
                column: "specialization_id");

            migrationBuilder.CreateIndex(
                name: "IX_specialization_major_id",
                table: "specialization",
                column: "major_id");

            migrationBuilder.CreateIndex(
                name: "IX_specialization_major_id_specialization_code",
                table: "specialization",
                columns: new[] { "major_id", "specialization_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_syllabus_created_by_author_role",
                table: "syllabus",
                columns: new[] { "created_by", "author_role" });

            migrationBuilder.CreateIndex(
                name: "IX_syllabus_subject_id",
                table: "syllabus",
                column: "subject_id");

            migrationBuilder.CreateIndex(
                name: "IX_syllabus_syllabus_code",
                table: "syllabus",
                column: "syllabus_code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_student_profile_specialization_specialization_id",
                table: "student_profile",
                column: "specialization_id",
                principalTable: "specialization",
                principalColumn: "specialization_id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_topic_syllabus_syllabus_id",
                table: "topic",
                column: "syllabus_id",
                principalTable: "syllabus",
                principalColumn: "syllabus_id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
