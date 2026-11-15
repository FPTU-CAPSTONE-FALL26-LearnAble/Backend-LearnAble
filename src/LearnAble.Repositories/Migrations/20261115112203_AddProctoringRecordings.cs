using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddProctoringRecordings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "recording_camera_unavailable_policy",
                table: "exam_attempt",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "recording_policy_version",
                table: "exam_attempt",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "recording_required",
                table: "exam_attempt",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "recording_retention_days",
                table: "exam_attempt",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "recording_upload_grace_seconds",
                table: "exam_attempt",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "proctoring_recording",
                columns: table => new
                {
                    recording_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_recording_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    storage_bucket = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    storage_prefix = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_sequence_number = table.Column<int>(type: "integer", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proctoring_recording", x => x.recording_id);
                    table.CheckConstraint("ck_proctoring_recording_dates", "expires_at > started_at AND (completed_at IS NULL OR completed_at >= started_at)");
                    table.CheckConstraint("ck_proctoring_recording_sequence", "last_sequence_number IS NULL OR (last_sequence_number >= 0 AND last_sequence_number <= 10000)");
                    table.ForeignKey(
                        name: "FK_proctoring_recording_exam_attempt_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempt",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proctoring_recording_university_university_id",
                        column: x => x.university_id,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "proctoring_recording_segment",
                columns: table => new
                {
                    segment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recording_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence_number = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    expected_size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    verified_size_bytes = table.Column<long>(type: "bigint", nullable: true),
                    checksum_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    started_offset_ms = table.Column<long>(type: "bigint", nullable: false),
                    duration_ms = table.Column<long>(type: "bigint", nullable: false),
                    verified_duration_ms = table.Column<long>(type: "bigint", nullable: true),
                    upload_object_key = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    object_key = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    storage_version_id = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    upload_url_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    upload_deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failure_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proctoring_recording_segment", x => x.segment_id);
                    table.CheckConstraint("ck_proctoring_segment_checksum", "checksum_sha256 ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_proctoring_segment_values", "sequence_number > 0 AND sequence_number <= 10000 AND expected_size_bytes > 0 AND started_offset_ms >= 0 AND duration_ms > 0");
                    table.CheckConstraint("ck_proctoring_segment_verified", "status <> 'Ready' OR (verified_at IS NOT NULL AND verified_size_bytes IS NOT NULL AND verified_duration_ms IS NOT NULL AND verified_size_bytes = expected_size_bytes AND verified_duration_ms > 0)");
                    table.ForeignKey(
                        name: "FK_proctoring_recording_segment_proctoring_recording_recording~",
                        column: x => x.recording_id,
                        principalTable: "proctoring_recording",
                        principalColumn: "recording_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_proctoring_recording_attempt_id_client_recording_id",
                table: "proctoring_recording",
                columns: new[] { "attempt_id", "client_recording_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_proctoring_recording_status_expires_at",
                table: "proctoring_recording",
                columns: new[] { "status", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "IX_proctoring_recording_university_id",
                table: "proctoring_recording",
                column: "university_id");

            migrationBuilder.CreateIndex(
                name: "IX_proctoring_recording_segment_recording_id_sequence_number",
                table: "proctoring_recording_segment",
                columns: new[] { "recording_id", "sequence_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_proctoring_recording_segment_status_upload_url_expires_at",
                table: "proctoring_recording_segment",
                columns: new[] { "status", "upload_url_expires_at" });
            migrationBuilder.Sql("""
                CREATE FUNCTION protect_proctoring_recording() RETURNS trigger AS $$
                BEGIN
                    IF ROW(NEW.attempt_id, NEW.university_id, NEW.client_recording_id, NEW.storage_bucket,
                           NEW.storage_prefix, NEW.started_at, NEW.expires_at) IS DISTINCT FROM
                       ROW(OLD.attempt_id, OLD.university_id, OLD.client_recording_id, OLD.storage_bucket,
                           OLD.storage_prefix, OLD.started_at, OLD.expires_at) THEN
                        RAISE EXCEPTION 'Recording identity and retention are immutable' USING ERRCODE = '23514';
                    END IF;
                    IF OLD.last_sequence_number IS NOT NULL AND
                       ROW(NEW.last_sequence_number, NEW.completed_at) IS DISTINCT FROM ROW(OLD.last_sequence_number, OLD.completed_at) THEN
                        RAISE EXCEPTION 'A completed recording cannot change its final sequence' USING ERRCODE = '23514';
                    END IF;
                    IF OLD.status = 'Deleted' AND NEW IS DISTINCT FROM OLD THEN
                        RAISE EXCEPTION 'Deleted recordings are immutable' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_protect_proctoring_recording BEFORE UPDATE ON proctoring_recording
                    FOR EACH ROW EXECUTE FUNCTION protect_proctoring_recording();

                CREATE FUNCTION protect_proctoring_segment() RETURNS trigger AS $$
                BEGIN
                    IF ROW(NEW.recording_id, NEW.sequence_number, NEW.content_type, NEW.expected_size_bytes,
                           NEW.checksum_sha256, NEW.started_offset_ms, NEW.duration_ms,
                           NEW.upload_object_key, NEW.object_key, NEW.created_at) IS DISTINCT FROM
                       ROW(OLD.recording_id, OLD.sequence_number, OLD.content_type, OLD.expected_size_bytes,
                           OLD.checksum_sha256, OLD.started_offset_ms, OLD.duration_ms,
                           OLD.upload_object_key, OLD.object_key, OLD.created_at) THEN
                        RAISE EXCEPTION 'Registered video identity and metadata are immutable' USING ERRCODE = '23514';
                    END IF;
                    IF OLD.status = 'Ready' AND (NEW.status NOT IN ('Ready', 'Deleted') OR
                        ROW(NEW.verified_size_bytes, NEW.verified_duration_ms, NEW.verified_at, NEW.storage_version_id) IS DISTINCT FROM
                        ROW(OLD.verified_size_bytes, OLD.verified_duration_ms, OLD.verified_at, OLD.storage_version_id)) THEN
                        RAISE EXCEPTION 'Verified video evidence is immutable' USING ERRCODE = '23514';
                    END IF;
                    IF OLD.status = 'Deleted' AND NEW IS DISTINCT FROM OLD THEN
                        RAISE EXCEPTION 'Deleted video segments are immutable' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_protect_proctoring_segment BEFORE UPDATE ON proctoring_recording_segment
                    FOR EACH ROW EXECUTE FUNCTION protect_proctoring_segment();

                CREATE FUNCTION protect_attempt_recording_policy() RETURNS trigger AS $$
                BEGIN
                    IF ROW(NEW.recording_required, NEW.recording_retention_days, NEW.recording_policy_version,
                           NEW.recording_camera_unavailable_policy, NEW.recording_upload_grace_seconds) IS DISTINCT FROM
                       ROW(OLD.recording_required, OLD.recording_retention_days, OLD.recording_policy_version,
                           OLD.recording_camera_unavailable_policy, OLD.recording_upload_grace_seconds) THEN
                        RAISE EXCEPTION 'Attempt recording policy is immutable' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_protect_attempt_recording_policy BEFORE UPDATE ON exam_attempt
                    FOR EACH ROW EXECUTE FUNCTION protect_attempt_recording_policy();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tr_protect_attempt_recording_policy ON exam_attempt;
                DROP FUNCTION protect_attempt_recording_policy();
                DROP TRIGGER tr_protect_proctoring_segment ON proctoring_recording_segment;
                DROP FUNCTION protect_proctoring_segment();
                DROP TRIGGER tr_protect_proctoring_recording ON proctoring_recording;
                DROP FUNCTION protect_proctoring_recording();
                """);
            migrationBuilder.DropTable(
                name: "proctoring_recording_segment");

            migrationBuilder.DropTable(
                name: "proctoring_recording");

            migrationBuilder.DropColumn(
                name: "recording_camera_unavailable_policy",
                table: "exam_attempt");

            migrationBuilder.DropColumn(
                name: "recording_policy_version",
                table: "exam_attempt");

            migrationBuilder.DropColumn(
                name: "recording_required",
                table: "exam_attempt");

            migrationBuilder.DropColumn(
                name: "recording_retention_days",
                table: "exam_attempt");

            migrationBuilder.DropColumn(
                name: "recording_upload_grace_seconds",
                table: "exam_attempt");
        }
    }
}
