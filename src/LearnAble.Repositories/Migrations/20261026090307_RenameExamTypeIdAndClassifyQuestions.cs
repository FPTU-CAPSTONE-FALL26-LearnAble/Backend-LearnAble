using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations;

public partial class RenameExamTypeIdAndClassifyQuestions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(name: "id", table: "exam_type", newName: "exam_type_id");
        // Nullable while existing development data is classified. Never assign Guid.Empty.
        migrationBuilder.AddColumn<Guid>(name: "exam_type_id", table: "question", type: "uuid", nullable: true);
        migrationBuilder.InsertData(
            table: "exam_type",
            columns: new[] { "exam_type_id", "code", "description", "is_active", "name" },
            values: new object[,]
            {
                { new Guid("b5fe0000-0000-0000-0000-000000000001"), "DEV_MIDTERM", null, true, "Midterm (development)" },
                { new Guid("b5fe0000-0000-0000-0000-000000000002"), "DEV_FINAL", null, true, "Final (development)" }
            });
        // Existing paper usage takes precedence. Multiple types are resolved using
        // a stable pseudo-random ordering; orphan questions choose an active type.
        // Only Question is updated; published question_snapshot values stay untouched.
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM question) AND NOT EXISTS (SELECT 1 FROM exam_type WHERE is_active) THEN
                    RAISE EXCEPTION 'An active exam type is required to classify existing development questions';
                END IF;
            END $$;
            UPDATE question q SET exam_type_id = COALESCE(
                (SELECT usage.exam_type_id
                 FROM (
                     SELECT DISTINCT es.exam_type_id
                     FROM exam_question eq
                     JOIN exam_paper ep ON ep.exam_paper_id = eq.exam_paper_id
                     JOIN exam_subject es ON es.exam_subject_id = ep.exam_subject_id
                     WHERE eq.question_id = q.question_id
                 ) usage
                 ORDER BY md5(q.question_id::text || usage.exam_type_id::text), usage.exam_type_id LIMIT 1),
                (SELECT t.exam_type_id FROM exam_type t WHERE t.is_active
                 ORDER BY md5(q.question_id::text || t.exam_type_id::text), t.exam_type_id LIMIT 1)
            ) WHERE q.exam_type_id IS NULL;
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM question WHERE exam_type_id IS NULL) THEN
                    RAISE EXCEPTION 'Some development questions could not be classified';
                END IF;
            END $$;
            """);
        migrationBuilder.AlterColumn<Guid>(name: "exam_type_id", table: "question", type: "uuid", nullable: false,
            oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);
        migrationBuilder.CreateIndex(name: "IX_question_exam_type_id", table: "question", column: "exam_type_id");
        migrationBuilder.AddForeignKey(name: "FK_question_exam_type_exam_type_id", table: "question", column: "exam_type_id",
            principalTable: "exam_type", principalColumn: "exam_type_id", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_question_exam_type_exam_type_id", table: "question");
        migrationBuilder.DropIndex(name: "IX_question_exam_type_id", table: "question");
        migrationBuilder.DropColumn(name: "exam_type_id", table: "question");
        // Keep catalog records that acquired exam-subject references after deployment.
        migrationBuilder.Sql("""
            DELETE FROM exam_type t
            WHERE t.exam_type_id IN ('b5fe0000-0000-0000-0000-000000000001', 'b5fe0000-0000-0000-0000-000000000002')
              AND NOT EXISTS (SELECT 1 FROM exam_subject s WHERE s.exam_type_id = t.exam_type_id);
            """);
        migrationBuilder.RenameColumn(name: "exam_type_id", table: "exam_type", newName: "id");
    }
}
