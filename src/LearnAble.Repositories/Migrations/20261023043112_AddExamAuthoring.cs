using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddExamAuthoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    entity_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    changes = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_log", x => x.id);
                    table.ForeignKey(
                        name: "FK_audit_log_app_user_actor_id",
                        column: x => x.actor_id,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_type",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_type", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "exam_subject",
                columns: table => new
                {
                    exam_subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    semester_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    instructions = table.Column<string>(type: "text", nullable: true),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    pass_score = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    shuffle_questions = table.Column<bool>(type: "boolean", nullable: false),
                    shuffle_options = table.Column<bool>(type: "boolean", nullable: false),
                    scoring_policy = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    camera_required = table.Column<bool>(type: "boolean", nullable: false),
                    camera_unavailable_policy = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    recording_retention_days = table.Column<int>(type: "integer", nullable: false),
                    max_attempts = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    feedback_policy = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    results_released_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    results_released_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_subject", x => x.exam_subject_id);
                    table.CheckConstraint("ck_exam_subject_settings", "duration_minutes > 0 AND pass_score >= 0 AND max_attempts > 0 AND recording_retention_days >= 0");
                    table.ForeignKey(
                        name: "FK_exam_subject_app_user_created_by",
                        column: x => x.created_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_subject_app_user_results_released_by",
                        column: x => x.results_released_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_subject_exam_type_exam_type_id",
                        column: x => x.exam_type_id,
                        principalTable: "exam_type",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_subject_semester_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semester",
                        principalColumn: "semester_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_subject_subject_subject_id",
                        column: x => x.subject_id,
                        principalTable: "subject",
                        principalColumn: "subject_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_paper",
                columns: table => new
                {
                    exam_paper_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paper_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_paper", x => x.exam_paper_id);
                    table.CheckConstraint("ck_exam_paper_version", "version > 0");
                    table.ForeignKey(
                        name: "FK_exam_paper_exam_subject_exam_subject_id",
                        column: x => x.exam_subject_id,
                        principalTable: "exam_subject",
                        principalColumn: "exam_subject_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_question",
                columns: table => new
                {
                    exam_question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_paper_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    max_score = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    question_snapshot = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_question", x => x.exam_question_id);
                    table.CheckConstraint("ck_exam_question_score_order", "max_score > 0 AND display_order > 0");
                    table.ForeignKey(
                        name: "FK_exam_question_exam_paper_exam_paper_id",
                        column: x => x.exam_paper_id,
                        principalTable: "exam_paper",
                        principalColumn: "exam_paper_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_exam_question_question_question_id",
                        column: x => x.question_id,
                        principalTable: "question",
                        principalColumn: "question_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_audit_log_actor_id",
                table: "audit_log",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_audit_log_entity_type_entity_id_occurred_at",
                table: "audit_log",
                columns: new[] { "entity_type", "entity_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_exam_paper_exam_subject_id_paper_code_version",
                table: "exam_paper",
                columns: new[] { "exam_subject_id", "paper_code", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_question_exam_paper_id_display_order",
                table: "exam_question",
                columns: new[] { "exam_paper_id", "display_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_question_exam_paper_id_question_id",
                table: "exam_question",
                columns: new[] { "exam_paper_id", "question_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_question_question_id",
                table: "exam_question",
                column: "question_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_subject_created_by",
                table: "exam_subject",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_exam_subject_exam_type_id",
                table: "exam_subject",
                column: "exam_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_subject_results_released_by",
                table: "exam_subject",
                column: "results_released_by");

            migrationBuilder.CreateIndex(
                name: "IX_exam_subject_semester_id",
                table: "exam_subject",
                column: "semester_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_subject_subject_id",
                table: "exam_subject",
                column: "subject_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_type_code",
                table: "exam_type",
                column: "code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_log");

            migrationBuilder.DropTable(
                name: "exam_question");

            migrationBuilder.DropTable(
                name: "exam_paper");

            migrationBuilder.DropTable(
                name: "exam_subject");

            migrationBuilder.DropTable(
                name: "exam_type");
        }
    }
}
