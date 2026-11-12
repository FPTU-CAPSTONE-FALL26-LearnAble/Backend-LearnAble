using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddExamAbsenceAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "absence_recorded_automatically",
                table: "student_exam_sheet",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "absent_at",
                table: "student_exam_sheet",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "absent_by",
                table: "student_exam_sheet",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "student_exam_sheet",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "attendance_finalized_at",
                table: "exam_schedule",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "attendance_policy_version",
                table: "exam_schedule",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "exam_attendance_event",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    previous_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    new_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_attendance_event", x => x.event_id);
                    table.ForeignKey(
                        name: "FK_exam_attendance_event_app_user_actor_id",
                        column: x => x.actor_id,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_attendance_event_exam_enrollment_enrollment_id",
                        column: x => x.enrollment_id,
                        principalTable: "exam_enrollment",
                        principalColumn: "enrollment_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_attendance_event_university_university_id",
                        column: x => x.university_id,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_student_exam_sheet_absent_by",
                table: "student_exam_sheet",
                column: "absent_by");

            migrationBuilder.CreateIndex(
                name: "ix_exam_schedule_attendance_pending",
                table: "exam_schedule",
                column: "exam_shift_id",
                filter: "attendance_policy_version = 1 AND attendance_finalized_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_exam_attendance_event_actor_id",
                table: "exam_attendance_event",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_attendance_event_enrollment_id_operation_id",
                table: "exam_attendance_event",
                columns: new[] { "enrollment_id", "operation_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_attendance_event_university_id_recorded_at",
                table: "exam_attendance_event",
                columns: new[] { "university_id", "recorded_at" });

            migrationBuilder.AddForeignKey(
                name: "FK_student_exam_sheet_app_user_absent_by",
                table: "student_exam_sheet",
                column: "absent_by",
                principalTable: "app_user",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_student_exam_sheet_app_user_absent_by",
                table: "student_exam_sheet");

            migrationBuilder.DropTable(
                name: "exam_attendance_event");

            migrationBuilder.DropIndex(
                name: "IX_student_exam_sheet_absent_by",
                table: "student_exam_sheet");

            migrationBuilder.DropIndex(
                name: "ix_exam_schedule_attendance_pending",
                table: "exam_schedule");

            migrationBuilder.DropColumn(
                name: "absence_recorded_automatically",
                table: "student_exam_sheet");

            migrationBuilder.DropColumn(
                name: "absent_at",
                table: "student_exam_sheet");

            migrationBuilder.DropColumn(
                name: "absent_by",
                table: "student_exam_sheet");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "student_exam_sheet");

            migrationBuilder.DropColumn(
                name: "attendance_finalized_at",
                table: "exam_schedule");

            migrationBuilder.DropColumn(
                name: "attendance_policy_version",
                table: "exam_schedule");
        }
    }
}
