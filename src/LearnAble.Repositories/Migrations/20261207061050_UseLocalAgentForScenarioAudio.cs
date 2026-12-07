using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class UseLocalAgentForScenarioAudio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "job_id",
                table: "exam_paper_scenario_audio_generation",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "language",
                table: "exam_paper_scenario_audio_generation",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "vi");

            migrationBuilder.AddColumn<Guid>(
                name: "local_agent_id",
                table: "exam_paper_scenario_audio_generation",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "local_lease_hash",
                table: "exam_paper_scenario_audio_generation",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "local_upload_key",
                table: "exam_paper_scenario_audio_generation",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "model_id",
                table: "exam_paper_scenario_audio_generation",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "model_version",
                table: "exam_paper_scenario_audio_generation",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "voice_id",
                table: "exam_paper_scenario_audio_generation",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            // Preserve existing Ready audio; invalidate outstanding server leases before Agent rollout.
            migrationBuilder.Sql("""
                UPDATE exam_paper_scenario_audio_generation SET job_id = gen_random_uuid();
                UPDATE exam_paper_scenario_audio_generation
                SET status = 'Pending', attempts = 0, locked_until = NULL, error_code = NULL,
                    next_attempt_at = CURRENT_TIMESTAMP, revision = gen_random_uuid()
                WHERE status NOT IN ('Ready', 'Cancelled');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_exam_paper_scenario_audio_generation_job_id",
                table: "exam_paper_scenario_audio_generation",
                column: "job_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_paper_scenario_audio_generation_local_agent_id",
                table: "exam_paper_scenario_audio_generation",
                column: "local_agent_id");

            migrationBuilder.AddForeignKey(
                name: "FK_exam_paper_scenario_audio_generation_tts_agent_registration~",
                table: "exam_paper_scenario_audio_generation",
                column: "local_agent_id",
                principalTable: "tts_agent_registration",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE exam_paper_scenario_audio_generation
                SET status = 'Pending', locked_until = NULL, attempts = 0,
                    next_attempt_at = CURRENT_TIMESTAMP, revision = gen_random_uuid()
                WHERE status = 'Processing';
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_exam_paper_scenario_audio_generation_tts_agent_registration~",
                table: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropIndex(
                name: "IX_exam_paper_scenario_audio_generation_job_id",
                table: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropIndex(
                name: "IX_exam_paper_scenario_audio_generation_local_agent_id",
                table: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropColumn(
                name: "job_id",
                table: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropColumn(
                name: "language",
                table: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropColumn(
                name: "local_agent_id",
                table: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropColumn(
                name: "local_lease_hash",
                table: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropColumn(
                name: "local_upload_key",
                table: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropColumn(
                name: "model_id",
                table: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropColumn(
                name: "model_version",
                table: "exam_paper_scenario_audio_generation");

            migrationBuilder.DropColumn(
                name: "voice_id",
                table: "exam_paper_scenario_audio_generation");
        }
    }
}
