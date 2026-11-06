using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddLecturerMarkingCompletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "marking_completed_at",
                table: "exam_result",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "marking_completed_by",
                table: "exam_result",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_result_marking_completed_by",
                table: "exam_result",
                column: "marking_completed_by");

            migrationBuilder.AddCheckConstraint(
                name: "ck_exam_result_marking_completion",
                table: "exam_result",
                sql: "(marking_completed_at IS NULL AND marking_completed_by IS NULL) OR (marking_completed_at IS NOT NULL AND marking_completed_by IS NOT NULL AND grading_status = 'Complete')");

            migrationBuilder.AddForeignKey(
                name: "FK_exam_result_app_user_marking_completed_by",
                table: "exam_result",
                column: "marking_completed_by",
                principalTable: "app_user",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_exam_result_app_user_marking_completed_by",
                table: "exam_result");

            migrationBuilder.DropIndex(
                name: "IX_exam_result_marking_completed_by",
                table: "exam_result");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exam_result_marking_completion",
                table: "exam_result");

            migrationBuilder.DropColumn(
                name: "marking_completed_at",
                table: "exam_result");

            migrationBuilder.DropColumn(
                name: "marking_completed_by",
                table: "exam_result");
        }
    }
}
