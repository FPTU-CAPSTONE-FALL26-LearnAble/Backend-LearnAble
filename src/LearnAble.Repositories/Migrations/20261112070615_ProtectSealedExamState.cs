using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class ProtectSealedExamState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION validate_exam_sheet_assignment() RETURNS trigger AS $$
                                DECLARE
                                    target_room uuid;
                                    target_start timestamptz;
                                    target_end timestamptz;
                                BEGIN
                                    SELECT COALESCE(s.room_id, sh.exam_room_id), sh.starts_at, sh.ends_at
                                      INTO target_room, target_start, target_end
                                      FROM exam_enrollment e
                                      JOIN exam_schedule s ON s.exam_schedule_id = e.exam_schedule_id
                                      JOIN exam_shift sh ON sh.exam_shift_id = s.exam_shift_id
                                     WHERE e.enrollment_id = NEW.enrollment_id;
                                    IF NOT EXISTS (SELECT 1 FROM room_seat WHERE seat_id = NEW.seat_id AND exam_room_id = target_room) THEN
                                        RAISE EXCEPTION 'Seat must belong to the scheduled room' USING ERRCODE = '23514';
                                    END IF;
                                    IF EXISTS (
                                        SELECT 1 FROM student_exam_sheet existing
                                        JOIN exam_enrollment e ON e.enrollment_id = existing.enrollment_id
                                        JOIN exam_schedule s ON s.exam_schedule_id = e.exam_schedule_id
                                        JOIN exam_shift sh ON sh.exam_shift_id = s.exam_shift_id
                                        WHERE existing.seat_id = NEW.seat_id
                                          AND existing.student_exam_sheet_id <> NEW.student_exam_sheet_id
                                          AND e.status = 'Registered' AND s.status <> 'Cancelled'
                                          AND sh.starts_at < target_end AND target_start < sh.ends_at
                                    ) THEN
                                        RAISE EXCEPTION 'Seat is already assigned during this shift' USING ERRCODE = '23505';
                                    END IF;
                                    RETURN NEW;
                                END;
                                $$ LANGUAGE plpgsql;
                CREATE FUNCTION protect_sealed_exam_version() RETURNS trigger AS $$
                BEGIN
                    IF TG_OP = 'DELETE' THEN
                        RAISE EXCEPTION 'Sealed versions cannot be deleted' USING ERRCODE = '23514';
                    END IF;
                    IF (to_jsonb(NEW) - 'status' - 'published_to_pool_at') IS DISTINCT FROM
                       (to_jsonb(OLD) - 'status' - 'published_to_pool_at') THEN
                        RAISE EXCEPTION 'Sealed version content and storage metadata are immutable' USING ERRCODE = '23514';
                    END IF;
                    IF OLD.status = 'Consumed' AND NEW IS DISTINCT FROM OLD THEN
                        RAISE EXCEPTION 'Consumed versions are immutable' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_protect_sealed_exam_version BEFORE UPDATE OR DELETE ON exam_paper_version
                FOR EACH ROW EXECUTE FUNCTION protect_sealed_exam_version();
                CREATE FUNCTION protect_sealed_exam_question() RETURNS trigger AS $$
                BEGIN
                    IF OLD.question_snapshot ? 'sealedVersion' THEN
                        RAISE EXCEPTION 'Sealed question references are immutable' USING ERRCODE = '23514';
                    END IF;
                    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_protect_sealed_exam_question BEFORE UPDATE OR DELETE ON exam_question
                FOR EACH ROW EXECUTE FUNCTION protect_sealed_exam_question();
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tr_protect_sealed_exam_question ON exam_question;
                DROP FUNCTION protect_sealed_exam_question();
                DROP TRIGGER tr_protect_sealed_exam_version ON exam_paper_version;
                DROP FUNCTION protect_sealed_exam_version();
                CREATE OR REPLACE FUNCTION validate_exam_sheet_assignment() RETURNS trigger AS $$
                                DECLARE
                                    target_room uuid;
                                    target_start timestamptz;
                                    target_end timestamptz;
                                BEGIN
                                    SELECT sh.exam_room_id, sh.starts_at, sh.ends_at
                                      INTO target_room, target_start, target_end
                                      FROM exam_enrollment e
                                      JOIN exam_schedule s ON s.exam_schedule_id = e.exam_schedule_id
                                      JOIN exam_shift sh ON sh.exam_shift_id = s.exam_shift_id
                                     WHERE e.enrollment_id = NEW.enrollment_id;
                                    IF NOT EXISTS (SELECT 1 FROM room_seat WHERE seat_id = NEW.seat_id AND exam_room_id = target_room) THEN
                                        RAISE EXCEPTION 'Seat must belong to the scheduled room' USING ERRCODE = '23514';
                                    END IF;
                                    IF EXISTS (
                                        SELECT 1 FROM student_exam_sheet existing
                                        JOIN exam_enrollment e ON e.enrollment_id = existing.enrollment_id
                                        JOIN exam_schedule s ON s.exam_schedule_id = e.exam_schedule_id
                                        JOIN exam_shift sh ON sh.exam_shift_id = s.exam_shift_id
                                        WHERE existing.seat_id = NEW.seat_id
                                          AND existing.student_exam_sheet_id <> NEW.student_exam_sheet_id
                                          AND e.status = 'Registered' AND s.status <> 'Cancelled'
                                          AND sh.starts_at < target_end AND target_start < sh.ends_at
                                    ) THEN
                                        RAISE EXCEPTION 'Seat is already assigned during this shift' USING ERRCODE = '23505';
                                    END IF;
                                    RETURN NEW;
                                END;
                                $$ LANGUAGE plpgsql;
                """);

        }
    }
}
