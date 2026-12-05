using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddExamPaperScenario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "preserve_question_order",
                table: "practice_session",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "scenario_snapshot",
                table: "practice_session",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "preserve_question_order",
                table: "practice_attempt",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "scenario_snapshot",
                table: "practice_attempt",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "instructions",
                table: "exam_paper",
                type: "character varying(10000)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "preserve_question_order",
                table: "exam_paper",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "scenario",
                table: "exam_paper",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scenario_snapshot",
                table: "exam_paper",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scenario_snapshot",
                table: "exam_attempt",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "exam_paper_scenario_audio",
                columns: table => new
                {
                    exam_paper_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bucket = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    object_key = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    source_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    content_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_paper_scenario_audio", x => x.exam_paper_id);
                    table.ForeignKey(
                        name: "FK_exam_paper_scenario_audio_exam_paper_exam_paper_id",
                        column: x => x.exam_paper_id,
                        principalTable: "exam_paper",
                        principalColumn: "exam_paper_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exam_paper_scenario_audio_generation",
                columns: table => new
                {
                    exam_paper_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    revision = table.Column<Guid>(type: "uuid", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    locked_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    error_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_paper_scenario_audio_generation", x => x.exam_paper_id);
                    table.ForeignKey(
                        name: "FK_exam_paper_scenario_audio_generation_exam_paper_exam_paper_~",
                        column: x => x.exam_paper_id,
                        principalTable: "exam_paper",
                        principalColumn: "exam_paper_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_exam_paper_scenario_audio_generation_status_next_attempt_at",
                table: "exam_paper_scenario_audio_generation",
                columns: new[] { "status", "next_attempt_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exam_paper_scenario_audio");

            migrationBuilder.DropTable(
                name: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropColumn(
                name: "preserve_question_order",
                table: "practice_session");

            migrationBuilder.DropColumn(
                name: "scenario_snapshot",
                table: "practice_session");

            migrationBuilder.DropColumn(
                name: "preserve_question_order",
                table: "practice_attempt");

            migrationBuilder.DropColumn(
                name: "scenario_snapshot",
                table: "practice_attempt");

            migrationBuilder.DropColumn(
                name: "instructions",
                table: "exam_paper");

            migrationBuilder.DropColumn(
                name: "preserve_question_order",
                table: "exam_paper");

            migrationBuilder.DropColumn(
                name: "scenario",
                table: "exam_paper");

            migrationBuilder.DropColumn(
                name: "scenario_snapshot",
                table: "exam_paper");

            migrationBuilder.DropColumn(
                name: "scenario_snapshot",
                table: "exam_attempt");
        }
    }
}
