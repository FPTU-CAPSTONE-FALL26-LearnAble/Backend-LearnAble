using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddExamAttemptIntegrityReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "exam_attempt_integrity_review",
                columns: table => new
                {
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    revision = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    resolved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    decision_reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_attempt_integrity_review", x => x.attempt_id);
                    table.CheckConstraint("ck_integrity_review_resolution", "(status = 'PendingReview' AND resolved_at IS NULL AND resolved_by IS NULL AND decision_reason IS NULL) OR (status <> 'PendingReview' AND resolved_at IS NOT NULL AND resolved_by IS NOT NULL AND decision_reason IS NOT NULL AND length(trim(decision_reason)) > 0)");
                    table.CheckConstraint("ck_integrity_review_status", "status IN ('PendingReview','Dismissed','Invalidated')");
                    table.ForeignKey(
                        name: "FK_exam_attempt_integrity_review_app_user_resolved_by",
                        column: x => x.resolved_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_attempt_integrity_review_exam_attempt_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempt",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_attempt_integrity_review_university_university_id",
                        column: x => x.university_id,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_attempt_integrity_event",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    report_kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    attempt_offset_ms = table.Column<long>(type: "bigint", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    request_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_attempt_integrity_event", x => x.event_id);
                    table.CheckConstraint("ck_integrity_event_kind", "(event_type = 'Reported' AND report_kind IS NOT NULL AND report_kind IN ('Suspected','Observed')) OR (event_type <> 'Reported' AND report_kind IS NULL AND attempt_offset_ms IS NULL)");
                    table.CheckConstraint("ck_integrity_event_type", "event_type IN ('Reported','Dismissed','Invalidated')");
                    table.CheckConstraint("ck_integrity_event_values", "length(trim(reason)) > 0 AND request_hash ~ '^[0-9a-f]{64}$' AND (attempt_offset_ms IS NULL OR attempt_offset_ms >= 0)");
                    table.ForeignKey(
                        name: "FK_exam_attempt_integrity_event_app_user_actor_id",
                        column: x => x.actor_id,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_attempt_integrity_event_exam_attempt_integrity_review_~",
                        column: x => x.attempt_id,
                        principalTable: "exam_attempt_integrity_review",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_integrity_event_actor_id",
                table: "exam_attempt_integrity_event",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_integrity_event_attempt_id_created_at_event_id",
                table: "exam_attempt_integrity_event",
                columns: new[] { "attempt_id", "created_at", "event_id" });

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_integrity_event_attempt_id_operation_id",
                table: "exam_attempt_integrity_event",
                columns: new[] { "attempt_id", "operation_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_integrity_review_resolved_by",
                table: "exam_attempt_integrity_review",
                column: "resolved_by");

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_integrity_review_university_id_status_updated_~",
                table: "exam_attempt_integrity_review",
                columns: new[] { "university_id", "status", "updated_at" });
            migrationBuilder.Sql("""
                CREATE FUNCTION protect_integrity_review() RETURNS trigger AS $$
                DECLARE school uuid;
                BEGIN
                    SELECT subject.university_id INTO school
                    FROM exam_attempt attempt
                    JOIN exam_enrollment enrollment ON enrollment.enrollment_id = attempt.enrollment_id
                    JOIN exam_schedule schedule ON schedule.exam_schedule_id = enrollment.exam_schedule_id
                    JOIN exam_subject exam ON exam.exam_subject_id = schedule.exam_subject_id
                    JOIN subject ON subject.subject_id = exam.subject_id
                    WHERE attempt.attempt_id = NEW.attempt_id;
                    IF school IS DISTINCT FROM NEW.university_id THEN
                        RAISE EXCEPTION 'Integrity review must belong to the attempt university' USING ERRCODE = '23514';
                    END IF;
                    IF EXISTS (SELECT 1 FROM exam_result WHERE attempt_id = NEW.attempt_id) OR
                       EXISTS (SELECT 1 FROM exam_attempt a JOIN exam_enrollment e ON e.enrollment_id = a.enrollment_id
                               JOIN exam_schedule s ON s.exam_schedule_id = e.exam_schedule_id
                               WHERE a.attempt_id = NEW.attempt_id AND s.results_released_at IS NOT NULL) THEN
                        RAISE EXCEPTION 'Integrity decisions must precede grading and result release' USING ERRCODE = '23514';
                    END IF;
                    IF TG_OP = 'UPDATE' THEN
                        IF ROW(NEW.attempt_id, NEW.university_id, NEW.created_at) IS DISTINCT FROM
                           ROW(OLD.attempt_id, OLD.university_id, OLD.created_at) OR OLD.status = 'Invalidated' THEN
                            RAISE EXCEPTION 'Review identity and invalidation decisions are immutable' USING ERRCODE = '23514';
                        END IF;
                        IF OLD.status = 'Dismissed' AND NEW.status <> 'PendingReview' THEN
                            RAISE EXCEPTION 'A dismissed review can only reopen with a new report' USING ERRCODE = '23514';
                        END IF;
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_protect_integrity_review BEFORE INSERT OR UPDATE ON exam_attempt_integrity_review
                    FOR EACH ROW EXECUTE FUNCTION protect_integrity_review();

                CREATE FUNCTION protect_integrity_event() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'Integrity history is append-only' USING ERRCODE = '23514';
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_protect_integrity_event BEFORE UPDATE OR DELETE ON exam_attempt_integrity_event
                    FOR EACH ROW EXECUTE FUNCTION protect_integrity_event();

                CREATE FUNCTION protect_integrity_grading() RETURNS trigger AS $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM exam_attempt_integrity_review
                               WHERE attempt_id = NEW.attempt_id AND status IN ('PendingReview','Invalidated')) THEN
                        RAISE EXCEPTION 'An unresolved or invalidated attempt cannot be graded' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_integrity_result BEFORE INSERT OR UPDATE ON exam_result
                    FOR EACH ROW EXECUTE FUNCTION protect_integrity_grading();
                CREATE TRIGGER tr_integrity_question_result BEFORE INSERT OR UPDATE ON exam_question_result
                    FOR EACH ROW EXECUTE FUNCTION protect_integrity_grading();
                CREATE TRIGGER tr_integrity_grading_assignment BEFORE INSERT OR UPDATE ON exam_grading_assignment
                    FOR EACH ROW EXECUTE FUNCTION protect_integrity_grading();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tr_integrity_result ON exam_result;
                DROP TRIGGER tr_integrity_question_result ON exam_question_result;
                DROP TRIGGER tr_integrity_grading_assignment ON exam_grading_assignment;
                DROP FUNCTION protect_integrity_grading();
                DROP TRIGGER tr_protect_integrity_event ON exam_attempt_integrity_event;
                DROP FUNCTION protect_integrity_event();
                DROP TRIGGER tr_protect_integrity_review ON exam_attempt_integrity_review;
                DROP FUNCTION protect_integrity_review();
                """);
            migrationBuilder.DropTable(
                name: "exam_attempt_integrity_event");

            migrationBuilder.DropTable(
                name: "exam_attempt_integrity_review");
        }
    }
}
