using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddExamActivityLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "activity_consent_at",
                table: "exam_enrollment",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "activity_policy_version",
                table: "exam_enrollment",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "activity_logging_enabled",
                table: "exam_attempt",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "activity_policy_version",
                table: "exam_attempt",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "activity_retention_days",
                table: "exam_attempt",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "activity_upload_grace_seconds",
                table: "exam_attempt",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "exam_activity_session",
                columns: table => new
                {
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    server_started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    timeline_anchor_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    time_basis = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    last_received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    schema_version = table.Column<int>(type: "integer", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_activity_session", x => x.session_id);
                    table.UniqueConstraint("AK_exam_activity_session_session_id_attempt_id", x => new { x.session_id, x.attempt_id });
                    table.CheckConstraint("ck_activity_session_schema", "schema_version = 1");
                    table.CheckConstraint("ck_activity_session_time_basis", "time_basis IN ('ServerAnchored','ClientReported','Unknown')");
                    table.ForeignKey(
                        name: "FK_exam_activity_session_exam_attempt_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempt",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_activity_session_university_university_id",
                        column: x => x.university_id,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_activity_log",
                columns: table => new
                {
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence_number = table.Column<long>(type: "bigint", nullable: false),
                    event_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    client_elapsed_ms = table.Column<long>(type: "bigint", nullable: false),
                    attempt_offset_ms = table.Column<long>(type: "bigint", nullable: true),
                    time_basis = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    exam_question_id = table.Column<Guid>(type: "uuid", nullable: true),
                    metadata = table.Column<string>(type: "jsonb", nullable: false),
                    event_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_activity_log", x => x.activity_id);
                    table.CheckConstraint("ck_activity_event_hash", "event_hash ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_activity_event_metadata", "jsonb_typeof(metadata) = 'object' AND octet_length(metadata::text) <= 4096");
                    table.CheckConstraint("ck_activity_event_time_basis", "time_basis IN ('ServerAnchored','ClientReported','Unknown')");
                    table.CheckConstraint("ck_activity_event_type", "event_type IN ('ANSWER_CHANGED','APP_SESSION_ENDED','APP_SESSION_RECOVERED','APP_SESSION_STARTED','CAMERA_RESTORED','CAMERA_UNAVAILABLE','COPY_ATTEMPTED','CUT_ATTEMPTED','EXAM_WINDOW_FOCUS_GAINED','EXAM_WINDOW_FOCUS_LOST','EXAM_WINDOW_MINIMIZED','EXAM_WINDOW_RESTORED','FOREGROUND_APP_CHANGED','FULLSCREEN_ENTERED','FULLSCREEN_EXITED','KEY_SHORTCUT_USED','MONITORED_APP_STARTED','MONITORED_APP_STOPPED','NETWORK_DISCONNECTED','NETWORK_RECONNECTED','PASTE_ATTEMPTED','QUESTION_OPENED','RECORDING_INTERRUPTED','RECORDING_RESUMED','SUBMIT_REQUESTED')");
                    table.CheckConstraint("ck_activity_event_values", "sequence_number > 0 AND sequence_number <= 1000000000 AND client_elapsed_ms >= 0 AND client_elapsed_ms <= 604800000 AND (attempt_offset_ms IS NULL OR attempt_offset_ms >= 0)");
                    table.ForeignKey(
                        name: "FK_exam_activity_log_attempt_question_snapshot_attempt_id_exam~",
                        columns: x => new { x.attempt_id, x.exam_question_id },
                        principalTable: "attempt_question_snapshot",
                        principalColumns: new[] { "attempt_id", "exam_question_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_activity_log_exam_activity_session_session_id_attempt_~",
                        columns: x => new { x.session_id, x.attempt_id },
                        principalTable: "exam_activity_session",
                        principalColumns: new[] { "session_id", "attempt_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_activity_log_exam_attempt_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempt",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_attempt_activity_policy",
                table: "exam_attempt",
                sql: "(activity_logging_enabled AND activity_policy_version IS NOT NULL AND length(activity_policy_version) > 0 AND activity_retention_days BETWEEN 1 AND 3650 AND activity_upload_grace_seconds BETWEEN 60 AND 3600) OR (NOT activity_logging_enabled AND activity_policy_version IS NULL AND activity_retention_days = 0 AND activity_upload_grace_seconds = 0)");

            migrationBuilder.CreateIndex(
                name: "IX_exam_activity_log_attempt_id_attempt_offset_ms_activity_id",
                table: "exam_activity_log",
                columns: new[] { "attempt_id", "attempt_offset_ms", "activity_id" });

            migrationBuilder.CreateIndex(
                name: "IX_exam_activity_log_attempt_id_client_event_id",
                table: "exam_activity_log",
                columns: new[] { "attempt_id", "client_event_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_activity_log_attempt_id_event_type_received_at",
                table: "exam_activity_log",
                columns: new[] { "attempt_id", "event_type", "received_at" });

            migrationBuilder.CreateIndex(
                name: "IX_exam_activity_log_attempt_id_exam_question_id",
                table: "exam_activity_log",
                columns: new[] { "attempt_id", "exam_question_id" });

            migrationBuilder.CreateIndex(
                name: "IX_exam_activity_log_session_id_attempt_id",
                table: "exam_activity_log",
                columns: new[] { "session_id", "attempt_id" });

            migrationBuilder.CreateIndex(
                name: "IX_exam_activity_log_session_id_sequence_number",
                table: "exam_activity_log",
                columns: new[] { "session_id", "sequence_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_activity_session_attempt_id_client_session_id",
                table: "exam_activity_session",
                columns: new[] { "attempt_id", "client_session_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_activity_session_expires_at",
                table: "exam_activity_session",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_exam_activity_session_university_id",
                table: "exam_activity_session",
                column: "university_id");
            migrationBuilder.Sql("""
                CREATE FUNCTION protect_exam_activity_log() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'Exam activity events are append-only' USING ERRCODE = '23514';
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_protect_exam_activity_log BEFORE UPDATE ON exam_activity_log
                    FOR EACH ROW EXECUTE FUNCTION protect_exam_activity_log();

                CREATE FUNCTION protect_exam_activity_session() RETURNS trigger AS $$
                BEGIN
                    IF ROW(NEW.session_id, NEW.attempt_id, NEW.university_id, NEW.client_session_id,
                           NEW.client_started_at, NEW.server_started_at, NEW.timeline_anchor_at,
                           NEW.time_basis, NEW.schema_version, NEW.expires_at) IS DISTINCT FROM
                       ROW(OLD.session_id, OLD.attempt_id, OLD.university_id, OLD.client_session_id,
                           OLD.client_started_at, OLD.server_started_at, OLD.timeline_anchor_at,
                           OLD.time_basis, OLD.schema_version, OLD.expires_at) THEN
                        RAISE EXCEPTION 'Activity session identity and retention are immutable' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_protect_exam_activity_session BEFORE UPDATE ON exam_activity_session
                    FOR EACH ROW EXECUTE FUNCTION protect_exam_activity_session();

                CREATE FUNCTION protect_attempt_activity_policy() RETURNS trigger AS $$
                BEGIN
                    IF ROW(NEW.activity_logging_enabled, NEW.activity_policy_version,
                           NEW.activity_retention_days, NEW.activity_upload_grace_seconds) IS DISTINCT FROM
                       ROW(OLD.activity_logging_enabled, OLD.activity_policy_version,
                           OLD.activity_retention_days, OLD.activity_upload_grace_seconds) THEN
                        RAISE EXCEPTION 'Attempt activity policy is immutable' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_protect_attempt_activity_policy BEFORE UPDATE ON exam_attempt
                    FOR EACH ROW EXECUTE FUNCTION protect_attempt_activity_policy();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tr_protect_attempt_activity_policy ON exam_attempt;
                DROP FUNCTION protect_attempt_activity_policy();
                DROP TRIGGER tr_protect_exam_activity_session ON exam_activity_session;
                DROP FUNCTION protect_exam_activity_session();
                DROP TRIGGER tr_protect_exam_activity_log ON exam_activity_log;
                DROP FUNCTION protect_exam_activity_log();
                """);
            migrationBuilder.DropTable(
                name: "exam_activity_log");

            migrationBuilder.DropTable(
                name: "exam_activity_session");

            migrationBuilder.DropCheckConstraint(
                name: "ck_attempt_activity_policy",
                table: "exam_attempt");

            migrationBuilder.DropColumn(
                name: "activity_consent_at",
                table: "exam_enrollment");

            migrationBuilder.DropColumn(
                name: "activity_policy_version",
                table: "exam_enrollment");

            migrationBuilder.DropColumn(
                name: "activity_logging_enabled",
                table: "exam_attempt");

            migrationBuilder.DropColumn(
                name: "activity_policy_version",
                table: "exam_attempt");

            migrationBuilder.DropColumn(
                name: "activity_retention_days",
                table: "exam_attempt");

            migrationBuilder.DropColumn(
                name: "activity_upload_grace_seconds",
                table: "exam_attempt");
        }
    }
}
