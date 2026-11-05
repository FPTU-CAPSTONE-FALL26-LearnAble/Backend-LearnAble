using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddExamResultReviewAndRelease : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "results_released_at",
                table: "exam_schedule",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "results_released_by",
                table: "exam_schedule",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "review_note",
                table: "exam_result",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reviewed_at",
                table: "exam_result",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reviewed_by",
                table: "exam_result",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_schedule_results_released_by",
                table: "exam_schedule",
                column: "results_released_by");

            migrationBuilder.AddCheckConstraint(
                name: "ck_exam_schedule_results_release",
                table: "exam_schedule",
                sql: "(results_released_at IS NULL AND results_released_by IS NULL) OR (results_released_at IS NOT NULL AND results_released_by IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_exam_result_reviewed_by",
                table: "exam_result",
                column: "reviewed_by");

            migrationBuilder.AddCheckConstraint(
                name: "ck_exam_result_review",
                table: "exam_result",
                sql: "(reviewed_at IS NULL AND reviewed_by IS NULL) OR (reviewed_at IS NOT NULL AND reviewed_by IS NOT NULL AND grading_status = 'Complete')");

            migrationBuilder.AddForeignKey(
                name: "FK_exam_result_app_user_reviewed_by",
                table: "exam_result",
                column: "reviewed_by",
                principalTable: "app_user",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_exam_schedule_app_user_results_released_by",
                table: "exam_schedule",
                column: "results_released_by",
                principalTable: "app_user",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_exam_result_app_user_reviewed_by",
                table: "exam_result");

            migrationBuilder.DropForeignKey(
                name: "FK_exam_schedule_app_user_results_released_by",
                table: "exam_schedule");

            migrationBuilder.DropIndex(
                name: "IX_exam_schedule_results_released_by",
                table: "exam_schedule");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exam_schedule_results_release",
                table: "exam_schedule");

            migrationBuilder.DropIndex(
                name: "IX_exam_result_reviewed_by",
                table: "exam_result");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exam_result_review",
                table: "exam_result");

            migrationBuilder.DropColumn(
                name: "results_released_at",
                table: "exam_schedule");

            migrationBuilder.DropColumn(
                name: "results_released_by",
                table: "exam_schedule");

            migrationBuilder.DropColumn(
                name: "review_note",
                table: "exam_result");

            migrationBuilder.DropColumn(
                name: "reviewed_at",
                table: "exam_result");

            migrationBuilder.DropColumn(
                name: "reviewed_by",
                table: "exam_result");
        }
    }
}
