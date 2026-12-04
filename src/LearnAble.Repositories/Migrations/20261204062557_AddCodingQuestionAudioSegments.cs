using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddCodingQuestionAudioSegments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_question_audio_generation_question_segment",
                table: "question_audio_generation");

            migrationBuilder.DropIndex(
                name: "IX_question_audio_question_id",
                table: "question_audio");

            migrationBuilder.AddColumn<string>(
                name: "segment",
                table: "question_audio_generation",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Question");

            migrationBuilder.AddColumn<string>(
                name: "segment",
                table: "question_audio",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Question");

            migrationBuilder.CreateIndex(
                name: "ux_question_audio_generation_question_segment",
                table: "question_audio_generation",
                columns: new[] { "question_id", "segment" },
                unique: true,
                filter: "option_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_question_audio_question_id_segment",
                table: "question_audio",
                columns: new[] { "question_id", "segment" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Older schema can store only the original question and option audio segments.
            migrationBuilder.Sql("DELETE FROM question_audio_generation WHERE segment <> 'Question';");
            migrationBuilder.Sql("DELETE FROM question_audio WHERE segment <> 'Question';");

            migrationBuilder.DropIndex(
                name: "ux_question_audio_generation_question_segment",
                table: "question_audio_generation");

            migrationBuilder.DropIndex(
                name: "IX_question_audio_question_id_segment",
                table: "question_audio");

            migrationBuilder.DropColumn(
                name: "segment",
                table: "question_audio_generation");

            migrationBuilder.DropColumn(
                name: "segment",
                table: "question_audio");

            migrationBuilder.CreateIndex(
                name: "ux_question_audio_generation_question_segment",
                table: "question_audio_generation",
                column: "question_id",
                unique: true,
                filter: "option_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_question_audio_question_id",
                table: "question_audio",
                column: "question_id",
                unique: true);
        }
    }
}
