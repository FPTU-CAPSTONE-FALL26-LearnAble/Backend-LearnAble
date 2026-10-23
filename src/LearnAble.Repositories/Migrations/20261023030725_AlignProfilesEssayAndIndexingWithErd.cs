using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AlignProfilesEssayAndIndexingWithErd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_student_profile",
                table: "student_profile");

            migrationBuilder.DropIndex(
                name: "IX_student_profile_user_id",
                table: "student_profile");

            migrationBuilder.DropPrimaryKey(
                name: "PK_lecturer_profile",
                table: "lecturer_profile");

            migrationBuilder.DropIndex(
                name: "IX_lecturer_profile_user_id",
                table: "lecturer_profile");

            migrationBuilder.DropColumn(
                name: "student_profile_id",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "lecturer_profile_id",
                table: "lecturer_profile");

            migrationBuilder.AddColumn<bool>(
                name: "audio_feedback_enabled",
                table: "student_profile",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "contrast_theme",
                table: "student_profile",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Default");

            migrationBuilder.AddColumn<short>(
                name: "font_size",
                table: "student_profile",
                type: "smallint",
                nullable: false,
                defaultValue: (short)16);

            migrationBuilder.AddColumn<string>(
                name: "preferred_input_method",
                table: "student_profile",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Keyboard");

            migrationBuilder.AddColumn<decimal>(
                name: "speech_rate",
                table: "student_profile",
                type: "numeric(3,2)",
                precision: 3,
                scale: 2,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<string>(
                name: "voice_code",
                table: "student_profile",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "zoom_percent",
                table: "student_profile",
                type: "smallint",
                nullable: false,
                defaultValue: (short)100);

            migrationBuilder.AddColumn<string>(
                name: "grading_criteria",
                table: "question",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "max_words",
                table: "question",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reference_answer",
                table: "question",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "indexing_status",
                table: "learning_material",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pending");

            migrationBuilder.AddColumn<string>(
                name: "processing_error",
                table: "learning_material",
                type: "text",
                nullable: true);

            // Convert existing values before dropping the legacy boolean; do not re-seed profiles.
            migrationBuilder.Sql("""
                UPDATE learning_material
                SET indexing_status = CASE WHEN is_indexed THEN 'Completed' ELSE 'Pending' END;
                """);

            migrationBuilder.DropColumn(
                name: "is_indexed",
                table: "learning_material");

            migrationBuilder.AddPrimaryKey(
                name: "PK_student_profile",
                table: "student_profile",
                column: "user_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_lecturer_profile",
                table: "lecturer_profile",
                column: "user_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_student_profile_preferences",
                table: "student_profile",
                sql: "speech_rate BETWEEN 0.50 AND 2.00 AND font_size BETWEEN 12 AND 48 AND zoom_percent BETWEEN 50 AND 300 AND contrast_theme IN ('Default','HighContrast','Light','Dark') AND preferred_input_method IN ('Keyboard','Voice')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_question_essay_fields",
                table: "question",
                sql: "(max_words IS NULL OR max_words > 0) AND (question_type = 'Essay' OR (reference_answer IS NULL AND grading_criteria IS NULL AND max_words IS NULL))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_student_profile",
                table: "student_profile");

            migrationBuilder.DropCheckConstraint(
                name: "ck_student_profile_preferences",
                table: "student_profile");

            migrationBuilder.DropCheckConstraint(
                name: "ck_question_essay_fields",
                table: "question");

            migrationBuilder.DropPrimaryKey(
                name: "PK_lecturer_profile",
                table: "lecturer_profile");

            migrationBuilder.DropColumn(
                name: "audio_feedback_enabled",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "contrast_theme",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "font_size",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "preferred_input_method",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "speech_rate",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "voice_code",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "zoom_percent",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "grading_criteria",
                table: "question");

            migrationBuilder.DropColumn(
                name: "max_words",
                table: "question");

            migrationBuilder.DropColumn(
                name: "reference_answer",
                table: "question");

            migrationBuilder.DropColumn(
                name: "processing_error",
                table: "learning_material");

            migrationBuilder.AddColumn<Guid>(
                name: "student_profile_id",
                table: "student_profile",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "lecturer_profile_id",
                table: "lecturer_profile",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<bool>(
                name: "is_indexed",
                table: "learning_material",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Old custom profile IDs cannot be recovered after Up; use UserId on downgrade.
            // For known seeds, restore their original IDs to match the historical seed model.
            migrationBuilder.Sql("""
                UPDATE student_profile SET student_profile_id = CASE user_id
                    WHEN '33333333-0000-0000-0000-000000000001'::uuid THEN '99999999-0000-0000-0000-000000000001'::uuid
                    WHEN '33333333-0000-0000-0000-000000000002'::uuid THEN '99999999-0000-0000-0000-000000000002'::uuid
                    WHEN '33333333-0000-0000-0000-000000000003'::uuid THEN '99999999-0000-0000-0000-000000000003'::uuid
                    WHEN '33333333-0000-0000-0000-000000000004'::uuid THEN '99999999-0000-0000-0000-000000000004'::uuid
                    WHEN '33333333-0000-0000-0000-000000000005'::uuid THEN '99999999-0000-0000-0000-000000000005'::uuid
                    WHEN '33333333-0000-0000-0000-000000000006'::uuid THEN '99999999-0000-0000-0000-000000000006'::uuid
                    WHEN '33333333-0000-0000-0000-000000000007'::uuid THEN '99999999-0000-0000-0000-000000000007'::uuid
                    WHEN '33333333-0000-0000-0000-000000000008'::uuid THEN '99999999-0000-0000-0000-000000000008'::uuid
                    WHEN '33333333-0000-0000-0000-000000000009'::uuid THEN '99999999-0000-0000-0000-000000000009'::uuid
                    WHEN '33333333-0000-0000-0000-000000000010'::uuid THEN '99999999-0000-0000-0000-000000000010'::uuid
                    WHEN '33333333-0000-0000-0000-000000000011'::uuid THEN '99999999-0000-0000-0000-000000000011'::uuid
                    ELSE user_id END;
                UPDATE lecturer_profile SET lecturer_profile_id = CASE user_id
                    WHEN '22222222-0000-0000-0000-000000000001'::uuid THEN '88888888-0000-0000-0000-000000000001'::uuid
                    WHEN '22222222-0000-0000-0000-000000000002'::uuid THEN '88888888-0000-0000-0000-000000000002'::uuid
                    WHEN '22222222-0000-0000-0000-000000000003'::uuid THEN '88888888-0000-0000-0000-000000000003'::uuid
                    WHEN '22222222-0000-0000-0000-000000000004'::uuid THEN '88888888-0000-0000-0000-000000000004'::uuid
                    WHEN '22222222-0000-0000-0000-000000000005'::uuid THEN '88888888-0000-0000-0000-000000000005'::uuid
                    WHEN '22222222-0000-0000-0000-000000000006'::uuid THEN '88888888-0000-0000-0000-000000000006'::uuid
                    WHEN '22222222-0000-0000-0000-000000000007'::uuid THEN '88888888-0000-0000-0000-000000000007'::uuid
                    WHEN '22222222-0000-0000-0000-000000000008'::uuid THEN '88888888-0000-0000-0000-000000000008'::uuid
                    WHEN '22222222-0000-0000-0000-000000000009'::uuid THEN '88888888-0000-0000-0000-000000000009'::uuid
                    WHEN '22222222-0000-0000-0000-000000000010'::uuid THEN '88888888-0000-0000-0000-000000000010'::uuid
                    WHEN '22222222-0000-0000-0000-000000000011'::uuid THEN '88888888-0000-0000-0000-000000000011'::uuid
                    ELSE user_id END;
                UPDATE learning_material SET is_indexed = indexing_status = 'Completed';
                """);

            migrationBuilder.DropColumn(
                name: "indexing_status",
                table: "learning_material");

            migrationBuilder.AddPrimaryKey(
                name: "PK_student_profile",
                table: "student_profile",
                column: "student_profile_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_lecturer_profile",
                table: "lecturer_profile",
                column: "lecturer_profile_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_profile_user_id",
                table: "student_profile",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lecturer_profile_user_id",
                table: "lecturer_profile",
                column: "user_id",
                unique: true);
        }
    }
}
