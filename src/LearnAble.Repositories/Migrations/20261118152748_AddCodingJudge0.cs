using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddCodingJudge0 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "coding_configuration",
                table: "question",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "coding_submission",
                columns: table => new
                {
                    SubmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    UniversityId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamAttemptId = table.Column<Guid>(type: "uuid", nullable: true),
                    PracticeAttemptId = table.Column<Guid>(type: "uuid", nullable: true),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    AnswerRevision = table.Column<long>(type: "bigint", nullable: false),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    IsSelected = table.Column<bool>(type: "boolean", nullable: false),
                    IsRun = table.Column<bool>(type: "boolean", nullable: false),
                    SourceCode = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    NextRunAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LeaseId = table.Column<Guid>(type: "uuid", nullable: true),
                    LeaseUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Score = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    ErrorCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    QueueBackoffs = table.Column<int>(type: "integer", nullable: false),
                    PublicResultJson = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coding_submission", x => x.SubmissionId);
                    table.CheckConstraint("ck_coding_submission_owner", "num_nonnulls(\"ExamAttemptId\", \"PracticeAttemptId\") = 1");
                    table.CheckConstraint("ck_coding_submission_revision", "\"AnswerRevision\" > 0 AND \"Sequence\" > 0");
                    table.ForeignKey(
                        name: "FK_coding_submission_app_user_StudentId",
                        column: x => x.StudentId,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_coding_submission_attempt_question_snapshot_ExamAttemptId_Q~",
                        columns: x => new { x.ExamAttemptId, x.QuestionId },
                        principalTable: "attempt_question_snapshot",
                        principalColumns: new[] { "attempt_id", "exam_question_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_coding_submission_practice_attempt_PracticeAttemptId",
                        column: x => x.PracticeAttemptId,
                        principalTable: "practice_attempt",
                        principalColumn: "practice_attempt_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_coding_submission_university_UniversityId",
                        column: x => x.UniversityId,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "coding_execution",
                columns: table => new
                {
                    ExecutionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    TestIndex = table.Column<int>(type: "integer", nullable: false),
                    AttemptNumber = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Token = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: true),
                    Outcome = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    TransientErrors = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coding_execution", x => x.ExecutionId);
                    table.ForeignKey(
                        name: "FK_coding_execution_coding_submission_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "coding_submission",
                        principalColumn: "SubmissionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_question_coding_configuration",
                table: "question",
                sql: "coding_configuration IS NULL OR question_type = 'Coding'");

            migrationBuilder.CreateIndex(
                name: "IX_coding_execution_SubmissionId_TestIndex_AttemptNumber",
                table: "coding_execution",
                columns: new[] { "SubmissionId", "TestIndex", "AttemptNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_coding_submission_ExamAttemptId_QuestionId_IsRun_Sequence",
                table: "coding_submission",
                columns: new[] { "ExamAttemptId", "QuestionId", "IsRun", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_coding_submission_ExamAttemptId_QuestionId_OperationId",
                table: "coding_submission",
                columns: new[] { "ExamAttemptId", "QuestionId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_coding_submission_PracticeAttemptId_QuestionId_IsRun_Sequen~",
                table: "coding_submission",
                columns: new[] { "PracticeAttemptId", "QuestionId", "IsRun", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_coding_submission_PracticeAttemptId_QuestionId_OperationId",
                table: "coding_submission",
                columns: new[] { "PracticeAttemptId", "QuestionId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_coding_submission_Status_NextRunAt",
                table: "coding_submission",
                columns: new[] { "Status", "NextRunAt" });

            migrationBuilder.CreateIndex(
                name: "IX_coding_submission_StudentId",
                table: "coding_submission",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_coding_submission_UniversityId",
                table: "coding_submission",
                column: "UniversityId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "coding_execution");

            migrationBuilder.DropTable(
                name: "coding_submission");

            migrationBuilder.DropCheckConstraint(
                name: "ck_question_coding_configuration",
                table: "question");

            migrationBuilder.DropColumn(
                name: "coding_configuration",
                table: "question");
        }
    }
}
