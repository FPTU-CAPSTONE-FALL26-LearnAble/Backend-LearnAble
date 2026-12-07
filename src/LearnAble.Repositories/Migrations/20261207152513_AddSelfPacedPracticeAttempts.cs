using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddSelfPacedPracticeAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_session_status",
                table: "practice_session");

            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_session_window",
                table: "practice_session");

            migrationBuilder.DropIndex(
                name: "IX_practice_attempt_practice_participant_id",
                table: "practice_attempt");

            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_attempt_window",
                table: "practice_attempt");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "opens_at",
                table: "practice_session",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.AlterColumn<int>(
                name: "duration_minutes",
                table: "practice_session",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "closes_at",
                table: "practice_session",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.AddColumn<string>(
                name: "access_scope",
                table: "practice_session",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Curriculum");

            migrationBuilder.AddColumn<string>(
                name: "mode",
                table: "practice_session",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Scheduled");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "deadline_at",
                table: "practice_attempt",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.AddColumn<int>(
                name: "attempt_number",
                table: "practice_attempt",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "end_operation_id",
                table: "practice_attempt",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "pass_score",
                table: "practice_attempt",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "revision",
                table: "practice_attempt",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<bool>(
                name: "show_answers",
                table: "practice_attempt",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "start_operation_id",
                table: "practice_attempt",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "practice_attempt",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                UPDATE practice_attempt AS a
                SET attempt_number = 1, start_operation_id = gen_random_uuid(), revision = gen_random_uuid(),
                    status = CASE WHEN a.submitted_at IS NULL THEN 'Active' ELSE 'Submitted' END,
                    pass_score = s.pass_score, show_answers = s.show_answers
                FROM practice_participant AS p JOIN practice_session AS s ON s.practice_session_id = p.practice_session_id
                WHERE p.practice_participant_id = a.practice_participant_id;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_access_scope",
                table: "practice_session",
                sql: "access_scope IN ('Curriculum','University')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_session_status",
                table: "practice_session",
                sql: "(mode = 'Scheduled' AND status IN ('Draft','Scheduled','Open','Closed','Cancelled')) OR (mode = 'SelfPaced' AND status IN ('Draft','Published','Unpublished'))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_session_window",
                table: "practice_session",
                sql: "(mode = 'Scheduled' AND opens_at IS NOT NULL AND closes_at IS NOT NULL AND closes_at > opens_at AND duration_minutes IS NOT NULL AND duration_minutes BETWEEN 1 AND 1440) OR (mode = 'SelfPaced' AND opens_at IS NULL AND closes_at IS NULL AND (duration_minutes IS NULL OR duration_minutes BETWEEN 1 AND 1440))");

            migrationBuilder.CreateIndex(
                name: "IX_practice_attempt_practice_participant_id_attempt_number",
                table: "practice_attempt",
                columns: new[] { "practice_participant_id", "attempt_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_practice_attempt_practice_participant_id_start_operation_id",
                table: "practice_attempt",
                columns: new[] { "practice_participant_id", "start_operation_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_practice_attempt_active",
                table: "practice_attempt",
                column: "practice_participant_id",
                unique: true,
                filter: "status = 'Active'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_attempt_status",
                table: "practice_attempt",
                sql: "attempt_number > 0 AND ((status = 'Active' AND submitted_at IS NULL) OR (status IN ('Submitted','Abandoned') AND submitted_at IS NOT NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_attempt_window",
                table: "practice_attempt",
                sql: "(deadline_at IS NULL OR deadline_at > started_at) AND (submitted_at IS NULL OR submitted_at >= started_at)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM practice_session WHERE mode = 'SelfPaced')
                       OR EXISTS (SELECT 1 FROM practice_attempt GROUP BY practice_participant_id HAVING count(*) > 1)
                    THEN RAISE EXCEPTION 'Cannot downgrade while SelfPaced activities or multiple attempts exist. Preserve these records before rollback.';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_access_scope",
                table: "practice_session");

            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_session_status",
                table: "practice_session");

            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_session_window",
                table: "practice_session");

            migrationBuilder.DropIndex(
                name: "IX_practice_attempt_practice_participant_id_attempt_number",
                table: "practice_attempt");

            migrationBuilder.DropIndex(
                name: "IX_practice_attempt_practice_participant_id_start_operation_id",
                table: "practice_attempt");

            migrationBuilder.DropIndex(
                name: "ux_practice_attempt_active",
                table: "practice_attempt");

            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_attempt_status",
                table: "practice_attempt");

            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_attempt_window",
                table: "practice_attempt");

            migrationBuilder.DropColumn(
                name: "access_scope",
                table: "practice_session");

            migrationBuilder.DropColumn(
                name: "mode",
                table: "practice_session");

            migrationBuilder.DropColumn(
                name: "attempt_number",
                table: "practice_attempt");

            migrationBuilder.DropColumn(
                name: "end_operation_id",
                table: "practice_attempt");

            migrationBuilder.DropColumn(
                name: "pass_score",
                table: "practice_attempt");

            migrationBuilder.DropColumn(
                name: "revision",
                table: "practice_attempt");

            migrationBuilder.DropColumn(
                name: "show_answers",
                table: "practice_attempt");

            migrationBuilder.DropColumn(
                name: "start_operation_id",
                table: "practice_attempt");

            migrationBuilder.DropColumn(
                name: "status",
                table: "practice_attempt");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "opens_at",
                table: "practice_session",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "duration_minutes",
                table: "practice_session",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "closes_at",
                table: "practice_session",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "deadline_at",
                table: "practice_attempt",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_session_status",
                table: "practice_session",
                sql: "status IN ('Draft','Scheduled','Open','Closed','Cancelled')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_session_window",
                table: "practice_session",
                sql: "closes_at > opens_at AND duration_minutes BETWEEN 1 AND 1440");

            migrationBuilder.CreateIndex(
                name: "IX_practice_attempt_practice_participant_id",
                table: "practice_attempt",
                column: "practice_participant_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_attempt_window",
                table: "practice_attempt",
                sql: "deadline_at > started_at AND (submitted_at IS NULL OR submitted_at >= started_at)");
        }
    }
}
