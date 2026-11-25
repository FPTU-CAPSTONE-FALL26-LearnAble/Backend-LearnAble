using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddLocalQuestionTts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "local_agent_id",
                table: "question_audio_generation",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "local_lease_hash",
                table: "question_audio_generation",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "local_request_key",
                table: "question_audio_generation",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "local_requested_by",
                table: "question_audio_generation",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "local_upload_key",
                table: "question_audio_generation",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "local_agent_id",
                table: "question_audio_generation");

            migrationBuilder.DropColumn(
                name: "local_lease_hash",
                table: "question_audio_generation");

            migrationBuilder.DropColumn(
                name: "local_request_key",
                table: "question_audio_generation");

            migrationBuilder.DropColumn(
                name: "local_requested_by",
                table: "question_audio_generation");

            migrationBuilder.DropColumn(
                name: "local_upload_key",
                table: "question_audio_generation");
        }
    }
}
