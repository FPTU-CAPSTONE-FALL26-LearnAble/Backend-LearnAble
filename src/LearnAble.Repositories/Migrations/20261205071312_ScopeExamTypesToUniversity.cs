using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class ScopeExamTypesToUniversity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_exam_type_code",
                table: "exam_type");

            migrationBuilder.AddColumn<Guid>(
                name: "university_id",
                table: "exam_type",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF (SELECT count(*) FROM university WHERE upper(code) = 'FPTU') <> 1 THEN
                        RAISE EXCEPTION 'Exactly one FPTU university is required to migrate exam types.';
                    END IF;
                END $$;

                -- Transaction-local data conversion only: no persistent legacy mapping.
                CREATE TEMP TABLE exam_type_conversion ON COMMIT DROP AS
                SELECT u.university_id, t.exam_type_id AS old_id,
                    md5('LearnAble.ExamType.' || u.university_id::text || t.exam_type_id::text)::uuid AS new_id
                FROM university u CROSS JOIN exam_type t
                WHERE upper(u.code) <> 'FPTU' AND (
                    EXISTS (SELECT 1 FROM question q JOIN topic tp ON tp.topic_id = q.topic_id
                        JOIN subject s ON s.subject_id = tp.subject_id WHERE s.university_id = u.university_id)
                    OR EXISTS (SELECT 1 FROM exam_subject e JOIN subject s ON s.subject_id = e.subject_id
                        WHERE s.university_id = u.university_id));

                UPDATE exam_type SET university_id = (SELECT university_id FROM university WHERE upper(code) = 'FPTU'),
                    code = upper(btrim(code));
                INSERT INTO exam_type (exam_type_id, university_id, code, name, description, is_active)
                SELECT m.new_id, m.university_id, t.code, t.name, t.description, t.is_active
                FROM exam_type_conversion m JOIN exam_type t ON t.exam_type_id = m.old_id;

                UPDATE question q SET exam_type_id = m.new_id
                FROM exam_type_conversion m, topic tp, subject s
                WHERE q.topic_id = tp.topic_id AND tp.subject_id = s.subject_id
                    AND s.university_id = m.university_id AND q.exam_type_id = m.old_id;
                UPDATE exam_subject e SET exam_type_id = m.new_id
                FROM exam_type_conversion m, subject s
                WHERE e.subject_id = s.subject_id AND s.university_id = m.university_id AND e.exam_type_id = m.old_id;

                CREATE FUNCTION pg_temp.convert_exam_type_json(payload jsonb, school uuid) RETURNS jsonb
                LANGUAGE plpgsql AS $$
                DECLARE converted jsonb;
                BEGIN
                    IF jsonb_typeof(payload) = 'object' THEN
                        SELECT coalesce(jsonb_object_agg(k,
                            CASE WHEN k = 'examTypeId' THEN coalesce(
                                (SELECT to_jsonb(new_id) FROM exam_type_conversion
                                    WHERE university_id = school AND old_id::text = v #>> '{}'), v)
                            ELSE pg_temp.convert_exam_type_json(v, school) END), '{}'::jsonb)
                        INTO converted FROM jsonb_each(payload) AS entries(k, v);
                        RETURN converted;
                    ELSIF jsonb_typeof(payload) = 'array' THEN
                        SELECT coalesce(jsonb_agg(pg_temp.convert_exam_type_json(v, school) ORDER BY n), '[]'::jsonb)
                        INTO converted FROM jsonb_array_elements(payload) WITH ORDINALITY AS entries(v, n);
                        RETURN converted;
                    END IF;
                    RETURN payload;
                END $$;

                UPDATE exam_question q SET question_snapshot = pg_temp.convert_exam_type_json(q.question_snapshot, s.university_id)
                FROM exam_paper p, exam_subject e, subject s
                WHERE q.exam_paper_id = p.exam_paper_id AND p.exam_subject_id = e.exam_subject_id
                    AND e.subject_id = s.subject_id AND EXISTS
                        (SELECT 1 FROM exam_type_conversion m WHERE m.university_id = s.university_id);
                UPDATE attempt_question_snapshot q SET content_snapshot = pg_temp.convert_exam_type_json(q.content_snapshot, s.university_id)
                FROM exam_attempt a, exam_paper p, exam_subject e, subject s
                WHERE q.attempt_id = a.attempt_id AND a.exam_paper_id = p.exam_paper_id
                    AND p.exam_subject_id = e.exam_subject_id AND e.subject_id = s.subject_id AND EXISTS
                        (SELECT 1 FROM exam_type_conversion m WHERE m.university_id = s.university_id);
                UPDATE practice_session ps SET snapshot_json = pg_temp.convert_exam_type_json(ps.snapshot_json, s.university_id)
                FROM exam_paper p, exam_subject e, subject s
                WHERE ps.exam_paper_id = p.exam_paper_id AND p.exam_subject_id = e.exam_subject_id
                    AND e.subject_id = s.subject_id AND EXISTS
                        (SELECT 1 FROM exam_type_conversion m WHERE m.university_id = s.university_id);
                UPDATE practice_attempt a SET snapshot_json = pg_temp.convert_exam_type_json(a.snapshot_json, s.university_id)
                FROM practice_participant pp, practice_session ps, exam_paper p, exam_subject e, subject s
                WHERE a.practice_participant_id = pp.practice_participant_id AND pp.practice_session_id = ps.practice_session_id
                    AND ps.exam_paper_id = p.exam_paper_id AND p.exam_subject_id = e.exam_subject_id
                    AND e.subject_id = s.subject_id AND EXISTS
                        (SELECT 1 FROM exam_type_conversion m WHERE m.university_id = s.university_id);
                DROP FUNCTION pg_temp.convert_exam_type_json(jsonb, uuid);
                """);

            migrationBuilder.CreateIndex(
                name: "IX_exam_type_university_id_code",
                table: "exam_type",
                columns: new[] { "university_id", "code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_exam_type_university_university_id",
                table: "exam_type",
                column: "university_id",
                principalTable: "university",
                principalColumn: "university_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("School catalogs cannot be merged automatically. Restore a backup or recreate the test database to roll back this migration.");
        }
    }
}
