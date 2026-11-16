using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemSignalIntegrityReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "actor_id",
                table: "exam_attempt_integrity_event",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "reason_code",
                table: "exam_attempt_integrity_event",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source",
                table: "exam_attempt_integrity_event",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Manual");

            migrationBuilder.CreateTable(
                name: "exam_attempt_signal_incident",
                columns: table => new
                {
                    incident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    detected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    recovered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    integrity_event_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_attempt_signal_incident", x => x.incident_id);
                    table.CheckConstraint("ck_signal_times", "detected_at >= last_seen_at AND (recovered_at IS NULL OR recovered_at > last_seen_at) AND (recovered_at IS NULL OR ended_at IS NULL)");
                    table.ForeignKey(
                        name: "FK_exam_attempt_signal_incident_exam_attempt_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempt",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_attempt_signal_incident_exam_attempt_integrity_event_i~",
                        column: x => x.integrity_event_id,
                        principalTable: "exam_attempt_integrity_event",
                        principalColumn: "event_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_monitoring_states_LastSeenAt",
                table: "exam_attempt_monitoring_states",
                column: "LastSeenAt");

            migrationBuilder.AddCheckConstraint(
                name: "ck_integrity_event_source",
                table: "exam_attempt_integrity_event",
                sql: "(source = 'Manual' AND actor_id IS NOT NULL) OR (source = 'System' AND actor_id IS NULL AND event_type = 'Reported' AND reason_code IS NOT NULL AND reason_code = 'APP_SIGNAL_LOST')");

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_signal_incident_attempt_id",
                table: "exam_attempt_signal_incident",
                column: "attempt_id",
                unique: true,
                filter: "recovered_at IS NULL AND ended_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_signal_incident_attempt_id_last_seen_at",
                table: "exam_attempt_signal_incident",
                columns: new[] { "attempt_id", "last_seen_at" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_signal_incident_integrity_event_id",
                table: "exam_attempt_signal_incident",
                column: "integrity_event_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Never delete recorded evidence or invent an actor when reverting the schema.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM exam_attempt_integrity_event WHERE source = 'System') OR
                       EXISTS (SELECT 1 FROM exam_attempt_signal_incident) THEN
                        RAISE EXCEPTION 'Cannot revert while system signal evidence exists; preserve and migrate that evidence explicitly.';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "exam_attempt_signal_incident");

            migrationBuilder.DropIndex(
                name: "IX_exam_attempt_monitoring_states_LastSeenAt",
                table: "exam_attempt_monitoring_states");

            migrationBuilder.DropCheckConstraint(
                name: "ck_integrity_event_source",
                table: "exam_attempt_integrity_event");

            migrationBuilder.DropColumn(
                name: "reason_code",
                table: "exam_attempt_integrity_event");

            migrationBuilder.DropColumn(
                name: "source",
                table: "exam_attempt_integrity_event");

            migrationBuilder.AlterColumn<Guid>(
                name: "actor_id",
                table: "exam_attempt_integrity_event",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
