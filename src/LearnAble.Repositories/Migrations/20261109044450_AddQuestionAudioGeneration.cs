using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddQuestionAudioGeneration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "question_audio_generation",
                columns: table => new
                {
                    generation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    option_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    content_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    locked_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    audio_storage_key = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    audio_duration_seconds = table.Column<decimal>(type: "numeric(9,3)", precision: 9, scale: 3, nullable: true),
                    tts_cache_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    voice = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    model_version = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_question_audio_generation", x => x.generation_id);
                    table.ForeignKey(
                        name: "FK_question_audio_generation_question_option_option_id",
                        column: x => x.option_id,
                        principalTable: "question_option",
                        principalColumn: "option_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_question_audio_generation_question_question_id",
                        column: x => x.question_id,
                        principalTable: "question",
                        principalColumn: "question_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_question_audio_generation_question_id",
                table: "question_audio_generation",
                column: "question_id");

            migrationBuilder.CreateIndex(
                name: "ix_question_audio_generation_status_next_attempt_at",
                table: "question_audio_generation",
                columns: new[] { "status", "next_attempt_at" });

            migrationBuilder.CreateIndex(
                name: "ux_question_audio_generation_option_id",
                table: "question_audio_generation",
                column: "option_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_question_audio_generation_question_segment",
                table: "question_audio_generation",
                column: "question_id",
                unique: true,
                filter: "option_id IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "question_audio_generation");
        }
    }
}
