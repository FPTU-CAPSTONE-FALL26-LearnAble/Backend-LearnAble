using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class CompleteStaffAccountAndAcademicManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "academic_revision",
                table: "student_profile",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "subjects_revision",
                table: "curriculum",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<bool>(
                name: "must_change_password",
                table: "app_user",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "revision",
                table: "app_user",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<long>(
                name: "security_version",
                table: "app_user",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "curriculum_subject",
                columns: table => new
                {
                    curriculum_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_curriculum_subject", x => new { x.curriculum_id, x.subject_id });
                    table.ForeignKey(
                        name: "FK_curriculum_subject_curriculum_curriculum_id",
                        column: x => x.curriculum_id,
                        principalTable: "curriculum",
                        principalColumn: "curriculum_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_curriculum_subject_subject_subject_id",
                        column: x => x.subject_id,
                        principalTable: "subject",
                        principalColumn: "subject_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "university_exam_policy",
                columns: table => new
                {
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    default_duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    shuffle_questions = table.Column<bool>(type: "boolean", nullable: false),
                    shuffle_options = table.Column<bool>(type: "boolean", nullable: false),
                    scoring_policy = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    camera_required = table.Column<bool>(type: "boolean", nullable: false),
                    camera_unavailable_policy = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    revision = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_university_exam_policy", x => x.university_id);
                    table.CheckConstraint("ck_university_exam_policy_duration", "default_duration_minutes BETWEEN 1 AND 1440");
                    table.ForeignKey(
                        name: "FK_university_exam_policy_app_user_updated_by",
                        column: x => x.updated_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_university_exam_policy_university_university_id",
                        column: x => x.university_id,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("11111111-0000-0000-0000-000000000001"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000001"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000002"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000003"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000004"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000005"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000006"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000007"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000008"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000009"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000010"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("22222222-0000-0000-0000-000000000011"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000001"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000002"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000003"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000004"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000005"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000006"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000007"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000008"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000009"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000010"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "app_user",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000011"),
                columns: new[] { "must_change_password", "revision", "security_version" },
                values: new object[] { false, new Guid("00000000-0000-0000-0000-000000000000"), 0L });

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000001"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000002"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000003"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000004"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000005"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000006"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000007"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000008"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000009"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000010"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "curriculum",
                keyColumn: "curriculum_id",
                keyValue: new Guid("77777777-0000-0000-0000-000000000011"),
                column: "subjects_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000001"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000002"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000003"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000004"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000005"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000006"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000007"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000008"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000009"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000010"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "student_profile",
                keyColumn: "user_id",
                keyValue: new Guid("33333333-0000-0000-0000-000000000011"),
                column: "academic_revision",
                value: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_curriculum_subject_subject_id",
                table: "curriculum_subject",
                column: "subject_id");

            migrationBuilder.CreateIndex(
                name: "IX_university_exam_policy_updated_by",
                table: "university_exam_policy",
                column: "updated_by");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "curriculum_subject");

            migrationBuilder.DropTable(
                name: "university_exam_policy");

            migrationBuilder.DropColumn(
                name: "academic_revision",
                table: "student_profile");

            migrationBuilder.DropColumn(
                name: "subjects_revision",
                table: "curriculum");

            migrationBuilder.DropColumn(
                name: "must_change_password",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "revision",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "security_version",
                table: "app_user");
        }
    }
}
