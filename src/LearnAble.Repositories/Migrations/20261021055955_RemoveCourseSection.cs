using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class RemoveCourseSection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "course_section");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "course_section",
                columns: table => new
                {
                    section_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lecturer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    semester_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lecturer_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Lecturer"),
                    capacity = table.Column<short>(type: "smallint", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    section_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Open")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_course_section", x => x.section_id);
                    table.ForeignKey(
                        name: "FK_course_section_app_user_lecturer_id_lecturer_role",
                        columns: x => new { x.lecturer_id, x.lecturer_role },
                        principalTable: "app_user",
                        principalColumns: new[] { "user_id", "role" },
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_course_section_semester_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semester",
                        principalColumn: "semester_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_course_section_subject_subject_id",
                        column: x => x.subject_id,
                        principalTable: "subject",
                        principalColumn: "subject_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "course_section",
                columns: new[] { "section_id", "capacity", "created_at", "lecturer_id", "lecturer_role", "section_code", "semester_id", "status", "subject_id" },
                values: new object[,]
                {
                    { new Guid("eeeeeeee-0000-0000-0000-000000000001"), (short)40, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", "PRO192-01", new Guid("dddddddd-0000-0000-0000-000000000001"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000001") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000002"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer", "DBI202-01", new Guid("dddddddd-0000-0000-0000-000000000002"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000002") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000003"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer", "AIM301-01", new Guid("dddddddd-0000-0000-0000-000000000003"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000003") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000004"), (short)40, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer", "IBP301-01", new Guid("dddddddd-0000-0000-0000-000000000004"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000004") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000005"), (short)25, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer", "GRA301-01", new Guid("dddddddd-0000-0000-0000-000000000005"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000005") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000006"), (short)25, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer", "MMC101-01", new Guid("dddddddd-0000-0000-0000-000000000006"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000006") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000007"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer", "CSD201-01", new Guid("dddddddd-0000-0000-0000-000000000007"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000007") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000008"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer", "NWC203-01", new Guid("dddddddd-0000-0000-0000-000000000008"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000008") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000009"), (short)45, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), "Lecturer", "MGM101-01", new Guid("dddddddd-0000-0000-0000-000000000009"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000009") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000010"), (short)40, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), "Lecturer", "MKT101-01", new Guid("dddddddd-0000-0000-0000-000000000010"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000010") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000011"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), "Lecturer", "ENG302-01", new Guid("dddddddd-0000-0000-0000-000000000011"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000011") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000012"), (short)45, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", "PRF192-01", new Guid("dddddddd-0000-0000-0000-000000000001"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000012") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000013"), (short)45, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer", "PRF101-01", new Guid("dddddddd-0000-0000-0000-000000000002"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000013") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000014"), (short)40, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer", "MAD101-01", new Guid("dddddddd-0000-0000-0000-000000000003"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000014") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000015"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer", "CEA201-01", new Guid("dddddddd-0000-0000-0000-000000000004"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000015") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000016"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer", "OSG202-01", new Guid("dddddddd-0000-0000-0000-000000000005"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000016") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000017"), (short)40, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer", "SWE201c-01", new Guid("dddddddd-0000-0000-0000-000000000006"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000017") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000018"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer", "SWR302-01", new Guid("dddddddd-0000-0000-0000-000000000007"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000018") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000019"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer", "PRN211-01", new Guid("dddddddd-0000-0000-0000-000000000008"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000019") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000020"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), "Lecturer", "PRN221-01", new Guid("dddddddd-0000-0000-0000-000000000009"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000020") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000021"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), "Lecturer", "PRN231-01", new Guid("dddddddd-0000-0000-0000-000000000010"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000021") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000022"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), "Lecturer", "PRJ301-01", new Guid("dddddddd-0000-0000-0000-000000000011"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000022") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000023"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", "PRJ311-01", new Guid("dddddddd-0000-0000-0000-000000000001"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000023") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000024"), (short)45, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer", "ITE302c-01", new Guid("dddddddd-0000-0000-0000-000000000002"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000024") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000025"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer", "SWE301-01", new Guid("dddddddd-0000-0000-0000-000000000003"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000025") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000026"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer", "AAL301-01", new Guid("dddddddd-0000-0000-0000-000000000004"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000026") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000027"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer", "AIW301-01", new Guid("dddddddd-0000-0000-0000-000000000005"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000027") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000028"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer", "NWC204-01", new Guid("dddddddd-0000-0000-0000-000000000006"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000028") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000029"), (short)25, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer", "SWP391-01", new Guid("dddddddd-0000-0000-0000-000000000007"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000029") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000030"), (short)25, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer", "SWP490-01", new Guid("dddddddd-0000-0000-0000-000000000008"), "Open", new Guid("aaaaaaaa-0000-0000-0000-000000000030") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_course_section_lecturer_id_lecturer_role",
                table: "course_section",
                columns: new[] { "lecturer_id", "lecturer_role" });

            migrationBuilder.CreateIndex(
                name: "IX_course_section_semester_id_section_code",
                table: "course_section",
                columns: new[] { "semester_id", "section_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_course_section_subject_id",
                table: "course_section",
                column: "subject_id");
        }
    }
}
