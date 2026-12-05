using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddQuestionPurpose : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "purpose",
                table: "question",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Official");

            migrationBuilder.CreateIndex(
                name: "IX_question_exam_type_id_topic_id_purpose_status",
                table: "question",
                columns: new[] { "exam_type_id", "topic_id", "purpose", "status" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_question_purpose",
                table: "question",
                sql: "purpose IN ('Official','Practice')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_question_exam_type_id_topic_id_purpose_status",
                table: "question");

            migrationBuilder.DropCheckConstraint(
                name: "ck_question_purpose",
                table: "question");

            migrationBuilder.DropColumn(
                name: "purpose",
                table: "question");
        }
    }
}
