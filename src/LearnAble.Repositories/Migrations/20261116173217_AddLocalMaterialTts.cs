using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddLocalMaterialTts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "material_slide",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    material_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    page_number = table.Column<int>(type: "integer", nullable: false),
                    original_text = table.Column<string>(type: "character varying(100000)", maxLength: 100000, nullable: false),
                    tts_text = table.Column<string>(type: "character varying(100000)", maxLength: 100000, nullable: false),
                    extraction_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    published_audio_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_material_slide", x => x.id);
                    table.ForeignKey(
                        name: "FK_material_slide_learning_material_material_id",
                        column: x => x.material_id,
                        principalTable: "learning_material",
                        principalColumn: "material_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tts_agent_registration",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lecturer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    security_version = table.Column<long>(type: "bigint", nullable: false),
                    device_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    agent_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    model_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    capabilities = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tts_agent_registration", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "slide_audio",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    slide_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    text_snapshot = table.Column<string>(type: "character varying(100000)", maxLength: 100000, nullable: false),
                    voice_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    speed = table.Column<decimal>(type: "numeric", nullable: false),
                    model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    model_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    object_key = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    duration_seconds = table.Column<double>(type: "double precision", nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_slide_audio", x => x.id);
                    table.ForeignKey(
                        name: "FK_slide_audio_material_slide_slide_id",
                        column: x => x.slide_id,
                        principalTable: "material_slide",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tts_generation_job",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    audio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lecturer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_key = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    agent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    lease_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    lease_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    upload_key = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    error_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tts_generation_job", x => x.id);
                    table.ForeignKey(
                        name: "FK_tts_generation_job_slide_audio_audio_id",
                        column: x => x.audio_id,
                        principalTable: "slide_audio",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_material_slide_material_id_source_hash_page_number",
                table: "material_slide",
                columns: new[] { "material_id", "source_hash", "page_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_slide_audio_slide_id_version",
                table: "slide_audio",
                columns: new[] { "slide_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tts_agent_registration_lecturer_id",
                table: "tts_agent_registration",
                column: "lecturer_id");

            migrationBuilder.CreateIndex(
                name: "IX_tts_agent_registration_token_hash",
                table: "tts_agent_registration",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tts_generation_job_audio_id",
                table: "tts_generation_job",
                column: "audio_id");

            migrationBuilder.CreateIndex(
                name: "IX_tts_generation_job_batch_id",
                table: "tts_generation_job",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "IX_tts_generation_job_lecturer_id_request_key",
                table: "tts_generation_job",
                columns: new[] { "lecturer_id", "request_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tts_generation_job_lecturer_id_status_created_at",
                table: "tts_generation_job",
                columns: new[] { "lecturer_id", "status", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tts_agent_registration");

            migrationBuilder.DropTable(
                name: "tts_generation_job");

            migrationBuilder.DropTable(
                name: "slide_audio");

            migrationBuilder.DropTable(
                name: "material_slide");
        }
    }
}
