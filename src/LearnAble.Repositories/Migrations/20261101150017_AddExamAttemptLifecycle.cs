using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddExamAttemptLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "exam_paper_id",
                table: "exam_schedule",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "exam_attempt",
                columns: table => new
                {
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_paper_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paper_version = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deadline_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    shift_ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    extra_time_minutes = table.Column<int>(type: "integer", nullable: false),
                    snapshot_version = table.Column<int>(type: "integer", nullable: false),
                    submission_reason = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finalized_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    receipt_id = table.Column<Guid>(type: "uuid", nullable: true),
                    receipt_json = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_attempt", x => x.attempt_id);
                    table.CheckConstraint("ck_exam_attempt_status", "status IN ('Active', 'Submitted', 'Cancelled')");
                    table.CheckConstraint("ck_exam_attempt_terminal", "(status = 'Submitted' AND submission_reason IN ('Student', 'Deadline') AND submitted_at IS NOT NULL AND finalized_at IS NOT NULL AND receipt_id IS NOT NULL AND receipt_json IS NOT NULL) OR (status <> 'Submitted' AND submission_reason IS NULL AND submitted_at IS NULL AND receipt_id IS NULL AND receipt_json IS NULL)");
                    table.CheckConstraint("ck_exam_attempt_timing", "deadline_at > started_at AND deadline_at <= shift_ends_at AND duration_minutes > 0 AND extra_time_minutes >= 0 AND paper_version > 0");
                    table.ForeignKey(
                        name: "FK_exam_attempt_exam_enrollment_enrollment_id",
                        column: x => x.enrollment_id,
                        principalTable: "exam_enrollment",
                        principalColumn: "enrollment_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_attempt_exam_paper_exam_paper_id",
                        column: x => x.exam_paper_id,
                        principalTable: "exam_paper",
                        principalColumn: "exam_paper_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "attempt_question_snapshot",
                columns: table => new
                {
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    question_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    content_snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    option_order = table.Column<string>(type: "jsonb", nullable: false),
                    max_score = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_attempt_question_snapshot", x => new { x.attempt_id, x.exam_question_id });
                    table.CheckConstraint("ck_attempt_question_snapshot", "position > 0 AND max_score > 0");
                    table.ForeignKey(
                        name: "FK_attempt_question_snapshot_exam_attempt_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempt",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_attempt_question_snapshot_exam_question_exam_question_id",
                        column: x => x.exam_question_id,
                        principalTable: "exam_question",
                        principalColumn: "exam_question_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "attempt_answer",
                columns: table => new
                {
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    answer_payload = table.Column<string>(type: "jsonb", nullable: false),
                    revision = table.Column<long>(type: "bigint", nullable: false),
                    last_operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    server_saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_attempt_answer", x => new { x.attempt_id, x.exam_question_id });
                    table.CheckConstraint("ck_attempt_answer_revision", "revision > 0");
                    table.ForeignKey(
                        name: "FK_attempt_answer_attempt_question_snapshot_attempt_id_exam_qu~",
                        columns: x => new { x.attempt_id, x.exam_question_id },
                        principalTable: "attempt_question_snapshot",
                        principalColumns: new[] { "attempt_id", "exam_question_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_operation",
                columns: table => new
                {
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    exam_question_id = table.Column<Guid>(type: "uuid", nullable: true),
                    request_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    hash_version = table.Column<int>(type: "integer", nullable: false),
                    accepted_revision = table.Column<long>(type: "bigint", nullable: true),
                    response_payload = table.Column<string>(type: "jsonb", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_operation", x => new { x.attempt_id, x.operation_id });
                    table.CheckConstraint("ck_exam_operation_shape", "octet_length(request_hash) = 32 AND ((operation_type = 'SaveAnswer' AND exam_question_id IS NOT NULL AND accepted_revision > 0) OR (operation_type = 'Submit' AND exam_question_id IS NULL AND accepted_revision IS NULL))");
                    table.ForeignKey(
                        name: "FK_exam_operation_attempt_question_snapshot_attempt_id_exam_qu~",
                        columns: x => new { x.attempt_id, x.exam_question_id },
                        principalTable: "attempt_question_snapshot",
                        principalColumns: new[] { "attempt_id", "exam_question_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_operation_exam_attempt_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempt",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_exam_schedule_exam_paper_id",
                table: "exam_schedule",
                column: "exam_paper_id");

            migrationBuilder.CreateIndex(
                name: "IX_attempt_question_snapshot_attempt_id_position",
                table: "attempt_question_snapshot",
                columns: new[] { "attempt_id", "position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_attempt_question_snapshot_exam_question_id",
                table: "attempt_question_snapshot",
                column: "exam_question_id");

            migrationBuilder.CreateIndex(
                name: "ix_exam_attempt_active_deadline",
                table: "exam_attempt",
                columns: new[] { "deadline_at", "attempt_id" },
                filter: "status = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_enrollment_id",
                table: "exam_attempt",
                column: "enrollment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_exam_paper_id",
                table: "exam_attempt",
                column: "exam_paper_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_receipt_id",
                table: "exam_attempt",
                column: "receipt_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_exam_operation_attempt_question",
                table: "exam_operation",
                columns: new[] { "attempt_id", "exam_question_id" },
                filter: "exam_question_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_exam_schedule_exam_paper_exam_paper_id",
                table: "exam_schedule",
                column: "exam_paper_id",
                principalTable: "exam_paper",
                principalColumn: "exam_paper_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_exam_schedule_exam_paper_exam_paper_id",
                table: "exam_schedule");

            migrationBuilder.DropTable(
                name: "attempt_answer");

            migrationBuilder.DropTable(
                name: "exam_operation");

            migrationBuilder.DropTable(
                name: "attempt_question_snapshot");

            migrationBuilder.DropTable(
                name: "exam_attempt");

            migrationBuilder.DropIndex(
                name: "IX_exam_schedule_exam_paper_id",
                table: "exam_schedule");

            migrationBuilder.DropColumn(
                name: "exam_paper_id",
                table: "exam_schedule");
        }
    }
}
