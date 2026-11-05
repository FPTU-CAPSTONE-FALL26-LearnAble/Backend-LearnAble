using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUnusedErdFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "primary_color",
                table: "university");

            migrationBuilder.DropColumn(
                name: "timezone",
                table: "university");

            migrationBuilder.DropColumn(
                name: "website",
                table: "university");

            migrationBuilder.DropColumn(
                name: "display_order",
                table: "topic");

            migrationBuilder.DropColumn(
                name: "current_semester",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "audio_hint_text",
                table: "question");

            migrationBuilder.DropColumn(
                name: "source_type",
                table: "question");

            migrationBuilder.DropColumn(
                name: "feedback_policy",
                table: "exam_subject");

            migrationBuilder.DropColumn(
                name: "total_credits",
                table: "curriculum");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Recreates columns with valid defaults/known seed values; deleted custom values are not recoverable.
            migrationBuilder.AddColumn<string>(
                name: "primary_color",
                table: "university",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "timezone",
                table: "university",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "Asia/Ho_Chi_Minh");

            migrationBuilder.AddColumn<string>(
                name: "website",
                table: "university",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "display_order",
                table: "topic",
                type: "smallint",
                nullable: false,
                defaultValue: (short)1);

            migrationBuilder.AddColumn<short>(
                name: "current_semester",
                table: "student_profile",
                type: "smallint",
                nullable: false,
                defaultValue: (short)1);

            migrationBuilder.AddColumn<string>(
                name: "audio_hint_text",
                table: "question",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_type",
                table: "question",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Manual");

            migrationBuilder.AddColumn<string>(
                name: "feedback_policy",
                table: "exam_subject",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "AfterRelease");

            migrationBuilder.AddColumn<short>(
                name: "total_credits",
                table: "curriculum",
                type: "smallint",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000001"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000002"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000003"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000004"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000005"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000006"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000007"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000008"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000009"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000010"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000011"),
                column: "total_credits",
                value: (short)145);

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000001"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000002"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000003"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000004"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000005"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000006"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000007"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000008"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000009"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000010"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000011"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000012"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000013"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000014"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000015"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000016"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000017"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000018"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000019"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000020"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000021"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000022"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000023"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000024"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000025"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000026"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000027"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000028"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000029"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("12121212-0000-0000-0000-000000000030"),
                columns: new[] { "audio_hint_text", "source_type" },
                values: new object[] { null, "Manual" });

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000001"),
                column: "current_semester",
                value: (short)8);

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000002"),
                column: "current_semester",
                value: (short)8);

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000003"),
                column: "current_semester",
                value: (short)6);

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000004"),
                column: "current_semester",
                value: (short)6);

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000005"),
                column: "current_semester",
                value: (short)4);

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000006"),
                column: "current_semester",
                value: (short)4);

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000007"),
                column: "current_semester",
                value: (short)4);

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000008"),
                column: "current_semester",
                value: (short)2);

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000009"),
                column: "current_semester",
                value: (short)9);

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000010"),
                column: "current_semester",
                value: (short)2);

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000011"),
                column: "current_semester",
                value: (short)9);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000001"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000002"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000003"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000004"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000005"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000006"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000007"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000008"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000009"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000010"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000011"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000012"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000013"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000014"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000015"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000016"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000017"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000018"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000019"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000020"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000021"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000022"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000023"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000024"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000025"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000026"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000027"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000028"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000029"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("cccccccc-0000-0000-0000-000000000030"),
                column: "display_order",
                value: (short)1);

            migrationBuilder.UpdateData(
                table: "university",
                keyColumn: "university_id",
                keyValue: new Guid("10101010-0000-0000-0000-000000000001"),
                columns: new[] { "primary_color", "timezone", "website" },
                values: new object[] { "#F37021", "Asia/Ho_Chi_Minh", "https://daihoc.fpt.edu.vn" });

            migrationBuilder.UpdateData(
                table: "university",
                keyColumn: "university_id",
                keyValue: new Guid("10101010-0000-0000-0000-000000000002"),
                columns: new[] { "primary_color", "timezone", "website" },
                values: new object[] { "#00539B", "Asia/Ho_Chi_Minh", "https://vnu.edu.vn" });

            migrationBuilder.UpdateData(
                table: "university",
                keyColumn: "university_id",
                keyValue: new Guid("10101010-0000-0000-0000-000000000003"),
                columns: new[] { "primary_color", "timezone", "website" },
                values: new object[] { "#004B8D", "Asia/Ho_Chi_Minh", "https://hcmut.edu.vn" });
        }
    }
}
