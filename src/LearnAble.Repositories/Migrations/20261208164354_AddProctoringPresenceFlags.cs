using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddProctoringPresenceFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_integrity_event_source",
                table: "exam_attempt_integrity_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activity_event_type",
                table: "exam_activity_log");

            migrationBuilder.AddCheckConstraint(
                name: "ck_integrity_event_source",
                table: "exam_attempt_integrity_event",
                sql: "(source = 'Manual' AND actor_id IS NOT NULL) OR (source = 'System' AND actor_id IS NULL AND event_type = 'Reported' AND reason_code IN ('APP_SIGNAL_LOST','CAMERA_UNAVAILABLE','MULTIPLE_PERSONS'))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activity_event_type",
                table: "exam_activity_log",
                sql: "event_type IN ('ANSWER_CHANGED','APP_SESSION_ENDED','APP_SESSION_RECOVERED','APP_SESSION_STARTED','CAMERA_RESTORED','CAMERA_UNAVAILABLE','COPY_ATTEMPTED','CUT_ATTEMPTED','EXAM_WINDOW_FOCUS_GAINED','EXAM_WINDOW_FOCUS_LOST','EXAM_WINDOW_MINIMIZED','EXAM_WINDOW_RESTORED','FOREGROUND_APP_CHANGED','FULLSCREEN_ENTERED','FULLSCREEN_EXITED','KEY_SHORTCUT_USED','MONITORED_APP_STARTED','MONITORED_APP_STOPPED','MULTIPLE_PERSONS_CLEARED','MULTIPLE_PERSONS_DETECTED','NETWORK_DISCONNECTED','NETWORK_RECONNECTED','PASTE_ATTEMPTED','PERSON_DETECTED','PERSON_NOT_DETECTED','QUESTION_OPENED','RECORDING_INTERRUPTED','RECORDING_RESUMED','SUBMIT_REQUESTED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_integrity_event_source",
                table: "exam_attempt_integrity_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activity_event_type",
                table: "exam_activity_log");

            migrationBuilder.AddCheckConstraint(
                name: "ck_integrity_event_source",
                table: "exam_attempt_integrity_event",
                sql: "(source = 'Manual' AND actor_id IS NOT NULL) OR (source = 'System' AND actor_id IS NULL AND event_type = 'Reported' AND reason_code IS NOT NULL AND reason_code = 'APP_SIGNAL_LOST')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activity_event_type",
                table: "exam_activity_log",
                sql: "event_type IN ('ANSWER_CHANGED','APP_SESSION_ENDED','APP_SESSION_RECOVERED','APP_SESSION_STARTED','CAMERA_RESTORED','CAMERA_UNAVAILABLE','COPY_ATTEMPTED','CUT_ATTEMPTED','EXAM_WINDOW_FOCUS_GAINED','EXAM_WINDOW_FOCUS_LOST','EXAM_WINDOW_MINIMIZED','EXAM_WINDOW_RESTORED','FOREGROUND_APP_CHANGED','FULLSCREEN_ENTERED','FULLSCREEN_EXITED','KEY_SHORTCUT_USED','MONITORED_APP_STARTED','MONITORED_APP_STOPPED','NETWORK_DISCONNECTED','NETWORK_RECONNECTED','PASTE_ATTEMPTED','QUESTION_OPENED','RECORDING_INTERRUPTED','RECORDING_RESUMED','SUBMIT_REQUESTED')");
        }
    }
}
