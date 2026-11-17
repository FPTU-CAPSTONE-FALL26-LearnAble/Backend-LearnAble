using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddLecturerPracticeSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "purpose",
                table: "exam_subject",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Legacy");

            migrationBuilder.CreateTable(
                name: "practice_session",
                columns: table => new
                {
                    practice_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_paper_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    opens_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closes_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    snapshot_json = table.Column<string>(type: "jsonb", nullable: false),
                    pass_score = table.Column<decimal>(type: "numeric", nullable: false),
                    revision = table.Column<Guid>(type: "uuid", nullable: false),
                    released_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    show_answers = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_practice_session", x => x.practice_session_id);
                    table.CheckConstraint("ck_practice_session_status", "status IN ('Draft','Scheduled','Open','Closed','Cancelled')");
                    table.CheckConstraint("ck_practice_session_window", "closes_at > opens_at AND duration_minutes BETWEEN 1 AND 1440");
                    table.ForeignKey(
                        name: "FK_practice_session_exam_paper_exam_paper_id",
                        column: x => x.exam_paper_id,
                        principalTable: "exam_paper",
                        principalColumn: "exam_paper_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "practice_participant",
                columns: table => new
                {
                    practice_participant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    extra_time_minutes = table.Column<int>(type: "integer", nullable: false),
                    accommodation_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_practice_participant", x => x.practice_participant_id);
                    table.CheckConstraint("ck_practice_extra_time", "extra_time_minutes BETWEEN 0 AND 1440");
                    table.ForeignKey(
                        name: "FK_practice_participant_app_user_student_id",
                        column: x => x.student_id,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_practice_participant_practice_session_practice_session_id",
                        column: x => x.practice_session_id,
                        principalTable: "practice_session",
                        principalColumn: "practice_session_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "practice_attempt",
                columns: table => new
                {
                    practice_attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_participant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deadline_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    submission_reason = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    snapshot_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_practice_attempt", x => x.practice_attempt_id);
                    table.CheckConstraint("ck_practice_attempt_window", "deadline_at > started_at AND (submitted_at IS NULL OR submitted_at >= started_at)");
                    table.ForeignKey(
                        name: "FK_practice_attempt_practice_participant_practice_participant_~",
                        column: x => x.practice_participant_id,
                        principalTable: "practice_participant",
                        principalColumn: "practice_participant_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "practice_answer",
                columns: table => new
                {
                    practice_attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payload_json = table.Column<string>(type: "jsonb", nullable: false),
                    revision = table.Column<long>(type: "bigint", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    score = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    graded_by = table.Column<Guid>(type: "uuid", nullable: true),
                    graded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    feedback = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_practice_answer", x => new { x.practice_attempt_id, x.question_id });
                    table.CheckConstraint("ck_practice_answer_values", "revision >= 0 AND (score IS NULL OR score >= 0)");
                    table.ForeignKey(
                        name: "FK_practice_answer_app_user_graded_by",
                        column: x => x.graded_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_practice_answer_practice_attempt_practice_attempt_id",
                        column: x => x.practice_attempt_id,
                        principalTable: "practice_attempt",
                        principalColumn: "practice_attempt_id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Preserve the old publish flow as Legacy; sealed exams remain Official.
            migrationBuilder.Sql("UPDATE exam_subject SET purpose = 'Official' WHERE requires_sealing;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_exam_subject_purpose",
                table: "exam_subject",
                sql: "purpose IN ('Legacy','Practice','Official') AND (purpose <> 'Practice' OR NOT requires_sealing) AND (purpose <> 'Official' OR requires_sealing)");

            migrationBuilder.CreateIndex(
                name: "IX_practice_answer_graded_by",
                table: "practice_answer",
                column: "graded_by");

            migrationBuilder.CreateIndex(
                name: "IX_practice_attempt_deadline_at",
                table: "practice_attempt",
                column: "deadline_at");

            migrationBuilder.CreateIndex(
                name: "IX_practice_attempt_practice_participant_id",
                table: "practice_attempt",
                column: "practice_participant_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_practice_participant_practice_session_id_student_id",
                table: "practice_participant",
                columns: new[] { "practice_session_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_practice_participant_student_id",
                table: "practice_participant",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "IX_practice_session_exam_paper_id",
                table: "practice_session",
                column: "exam_paper_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "practice_answer");

            migrationBuilder.DropTable(
                name: "practice_attempt");

            migrationBuilder.DropTable(
                name: "practice_participant");

            migrationBuilder.DropTable(
                name: "practice_session");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exam_subject_purpose",
                table: "exam_subject");

            migrationBuilder.DropColumn(
                name: "purpose",
                table: "exam_subject");
        }
    }
}
