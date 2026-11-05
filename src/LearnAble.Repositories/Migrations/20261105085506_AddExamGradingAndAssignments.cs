using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddExamGradingAndAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "results_revision",
                table: "exam_schedule",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql("UPDATE exam_schedule SET results_revision = gen_random_uuid() WHERE results_revision = '00000000-0000-0000-0000-000000000000'");

            migrationBuilder.CreateTable(
                name: "exam_grading_assignment",
                columns: table => new
                {
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lecturer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_by = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    assignment_note = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_grading_assignment", x => x.attempt_id);
                    table.ForeignKey(
                        name: "FK_exam_grading_assignment_app_user_assigned_by",
                        column: x => x.assigned_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_grading_assignment_exam_attempt_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempt",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_grading_assignment_lecturer_profile_lecturer_id",
                        column: x => x.lecturer_id,
                        principalTable: "lecturer_profile",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_result",
                columns: table => new
                {
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    auto_score = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    manual_score = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    total_score = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    max_score = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    grading_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    scoring_policy = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    engine_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    source_answer_digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    graded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    graded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_result", x => x.attempt_id);
                    table.CheckConstraint("ck_exam_result_score", "max_score > 0 AND auto_score >= 0 AND auto_score <= max_score AND (manual_score IS NULL OR manual_score >= 0) AND (total_score IS NULL OR (total_score >= 0 AND total_score <= max_score AND manual_score IS NOT NULL AND total_score = auto_score + manual_score)) AND ((grading_status = 'Complete' AND total_score IS NOT NULL) OR (grading_status IN ('Pending','NeedsManual') AND total_score IS NULL))");
                    table.ForeignKey(
                        name: "FK_exam_result_app_user_graded_by",
                        column: x => x.graded_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_result_exam_attempt_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempt",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_question_result",
                columns: table => new
                {
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    score = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    max_score = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    grading_method = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    source_answer_revision = table.Column<long>(type: "bigint", nullable: false),
                    source_snapshot_digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    graded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    graded_by = table.Column<Guid>(type: "uuid", nullable: true),
                    feedback = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_question_result", x => new { x.attempt_id, x.exam_question_id });
                    table.CheckConstraint("ck_exam_question_result_score", "max_score > 0 AND source_answer_revision >= 0 AND (score IS NULL OR (score >= 0 AND score <= max_score)) AND grading_method IN ('Automatic','Manual')");
                    table.ForeignKey(
                        name: "FK_exam_question_result_app_user_graded_by",
                        column: x => x.graded_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_question_result_attempt_question_snapshot_attempt_id_e~",
                        columns: x => new { x.attempt_id, x.exam_question_id },
                        principalTable: "attempt_question_snapshot",
                        principalColumns: new[] { "attempt_id", "exam_question_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_question_result_exam_result_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_result",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_exam_grading_assignment_assigned_by",
                table: "exam_grading_assignment",
                column: "assigned_by");

            migrationBuilder.CreateIndex(
                name: "IX_exam_grading_assignment_lecturer_id",
                table: "exam_grading_assignment",
                column: "lecturer_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_question_result_graded_by",
                table: "exam_question_result",
                column: "graded_by");

            migrationBuilder.CreateIndex(
                name: "IX_exam_result_graded_by",
                table: "exam_result",
                column: "graded_by");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exam_grading_assignment");

            migrationBuilder.DropTable(
                name: "exam_question_result");

            migrationBuilder.DropTable(
                name: "exam_result");

            migrationBuilder.DropColumn(
                name: "results_revision",
                table: "exam_schedule");
        }
    }
}
