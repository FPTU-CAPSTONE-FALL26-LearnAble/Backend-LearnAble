using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddAcademicStructureAndQuestionBank : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RefreshTokens_Users_UserId",
                table: "RefreshTokens");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.CreateTable(
                name: "app_user",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    full_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: true),
                    gender = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Active"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_app_user", x => x.user_id);
                    table.UniqueConstraint("ak_app_user_user_id_role", x => new { x.user_id, x.role });
                });

            migrationBuilder.CreateTable(
                name: "department",
                columns: table => new
                {
                    department_id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    department_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_department", x => x.department_id);
                });

            migrationBuilder.CreateTable(
                name: "semester",
                columns: table => new
                {
                    semester_id = table.Column<Guid>(type: "uuid", nullable: false),
                    semester_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    semester_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    academic_year = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Planned"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_semester", x => x.semester_id);
                    table.CheckConstraint("ck_semester_dates", "end_date > start_date");
                });

            migrationBuilder.CreateTable(
                name: "lecturer_profile",
                columns: table => new
                {
                    lecturer_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Lecturer"),
                    department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    academic_rank = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    office_room = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    hire_date = table.Column<DateOnly>(type: "date", nullable: true),
                    bio = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lecturer_profile", x => x.lecturer_profile_id);
                    table.ForeignKey(
                        name: "FK_lecturer_profile_app_user_user_id_user_role",
                        columns: x => new { x.user_id, x.user_role },
                        principalTable: "app_user",
                        principalColumns: new[] { "user_id", "role" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_lecturer_profile_department_department_id",
                        column: x => x.department_id,
                        principalTable: "department",
                        principalColumn: "department_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "major",
                columns: table => new
                {
                    major_id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: false),
                    major_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    major_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_major", x => x.major_id);
                    table.ForeignKey(
                        name: "FK_major_department_department_id",
                        column: x => x.department_id,
                        principalTable: "department",
                        principalColumn: "department_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "subject",
                columns: table => new
                {
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subject_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    subject_name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    subject_name_vi = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subject", x => x.subject_id);
                    table.ForeignKey(
                        name: "FK_subject_department_department_id",
                        column: x => x.department_id,
                        principalTable: "department",
                        principalColumn: "department_id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "curriculum",
                columns: table => new
                {
                    curriculum_id = table.Column<Guid>(type: "uuid", nullable: false),
                    major_id = table.Column<Guid>(type: "uuid", nullable: false),
                    curriculum_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    curriculum_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "1.0"),
                    intake_year = table.Column<short>(type: "smallint", nullable: false),
                    effective_from = table.Column<DateOnly>(type: "date", nullable: true),
                    effective_to = table.Column<DateOnly>(type: "date", nullable: true),
                    total_credits = table.Column<short>(type: "smallint", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    approved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_curriculum", x => x.curriculum_id);
                    table.CheckConstraint("ck_curriculum_effective_dates", "effective_to > effective_from");
                    table.ForeignKey(
                        name: "FK_curriculum_app_user_approved_by",
                        column: x => x.approved_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_curriculum_major_major_id",
                        column: x => x.major_id,
                        principalTable: "major",
                        principalColumn: "major_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "specialization",
                columns: table => new
                {
                    specialization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    major_id = table.Column<Guid>(type: "uuid", nullable: false),
                    specialization_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    specialization_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_specialization", x => x.specialization_id);
                    table.ForeignKey(
                        name: "FK_specialization_major_major_id",
                        column: x => x.major_id,
                        principalTable: "major",
                        principalColumn: "major_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "course_section",
                columns: table => new
                {
                    section_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    semester_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lecturer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lecturer_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Lecturer"),
                    section_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    capacity = table.Column<short>(type: "smallint", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Open"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_course_section", x => x.section_id);
                    table.ForeignKey(
                        name: "FK_course_section_app_user_lecturer_id_lecturer_role",
                        columns: x => new { x.lecturer_id, x.lecturer_role },
                        principalTable: "app_user",
                        principalColumns: new[] { "user_id", "role" },
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_course_section_semester_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semester",
                        principalColumn: "semester_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_course_section_subject_subject_id",
                        column: x => x.subject_id,
                        principalTable: "subject",
                        principalColumn: "subject_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "syllabus",
                columns: table => new
                {
                    syllabus_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    author_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Lecturer"),
                    syllabus_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    syllabus_name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "1.0"),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_syllabus", x => x.syllabus_id);
                    table.ForeignKey(
                        name: "FK_syllabus_app_user_created_by_author_role",
                        columns: x => new { x.created_by, x.author_role },
                        principalTable: "app_user",
                        principalColumns: new[] { "user_id", "role" },
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_syllabus_subject_subject_id",
                        column: x => x.subject_id,
                        principalTable: "subject",
                        principalColumn: "subject_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "student_profile",
                columns: table => new
                {
                    student_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Student"),
                    major_id = table.Column<Guid>(type: "uuid", nullable: false),
                    specialization_id = table.Column<Guid>(type: "uuid", nullable: true),
                    curriculum_id = table.Column<Guid>(type: "uuid", nullable: false),
                    intake_year = table.Column<short>(type: "smallint", nullable: false),
                    current_semester = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    enrollment_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Studying"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_student_profile", x => x.student_profile_id);
                    table.ForeignKey(
                        name: "FK_student_profile_app_user_user_id_user_role",
                        columns: x => new { x.user_id, x.user_role },
                        principalTable: "app_user",
                        principalColumns: new[] { "user_id", "role" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_student_profile_curriculum_curriculum_id",
                        column: x => x.curriculum_id,
                        principalTable: "curriculum",
                        principalColumn: "curriculum_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_profile_major_major_id",
                        column: x => x.major_id,
                        principalTable: "major",
                        principalColumn: "major_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_profile_specialization_specialization_id",
                        column: x => x.specialization_id,
                        principalTable: "specialization",
                        principalColumn: "specialization_id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "topic",
                columns: table => new
                {
                    topic_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    syllabus_id = table.Column<Guid>(type: "uuid", nullable: true),
                    topic_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    topic_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    display_order = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_topic", x => x.topic_id);
                    table.ForeignKey(
                        name: "FK_topic_subject_subject_id",
                        column: x => x.subject_id,
                        principalTable: "subject",
                        principalColumn: "subject_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_topic_syllabus_syllabus_id",
                        column: x => x.syllabus_id,
                        principalTable: "syllabus",
                        principalColumn: "syllabus_id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "learning_material",
                columns: table => new
                {
                    material_id = table.Column<Guid>(type: "uuid", nullable: false),
                    topic_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    uploader_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Lecturer"),
                    title = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    material_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    file_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    mime_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    file_size_bytes = table.Column<long>(type: "bigint", nullable: true),
                    page_count = table.Column<int>(type: "integer", nullable: true),
                    ocr_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    ocr_text = table.Column<string>(type: "text", nullable: true),
                    is_tts_ready = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_indexed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_learning_material", x => x.material_id);
                    table.ForeignKey(
                        name: "FK_learning_material_app_user_uploaded_by_uploader_role",
                        columns: x => new { x.uploaded_by, x.uploader_role },
                        principalTable: "app_user",
                        principalColumns: new[] { "user_id", "role" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_learning_material_topic_topic_id",
                        column: x => x.topic_id,
                        principalTable: "topic",
                        principalColumn: "topic_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "question",
                columns: table => new
                {
                    question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    topic_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    creator_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Lecturer"),
                    content = table.Column<string>(type: "text", nullable: false),
                    question_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    difficulty = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "Medium"),
                    audio_hint_text = table.Column<string>(type: "text", nullable: true),
                    default_score = table.Column<decimal>(type: "numeric(4,2)", nullable: false, defaultValue: 1.00m),
                    source_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Manual"),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_question", x => x.question_id);
                    table.ForeignKey(
                        name: "FK_question_app_user_created_by_creator_role",
                        columns: x => new { x.created_by, x.creator_role },
                        principalTable: "app_user",
                        principalColumns: new[] { "user_id", "role" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_question_topic_topic_id",
                        column: x => x.topic_id,
                        principalTable: "topic",
                        principalColumn: "topic_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "question_option",
                columns: table => new
                {
                    option_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    content = table.Column<string>(type: "text", nullable: false),
                    is_correct = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    display_order = table.Column<short>(type: "smallint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_question_option", x => x.option_id);
                    table.ForeignKey(
                        name: "FK_question_option_question_question_id",
                        column: x => x.question_id,
                        principalTable: "question",
                        principalColumn: "question_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "app_user",
                columns: new[] { "user_id", "created_at", "date_of_birth", "email", "full_name", "gender", "password_hash", "phone", "role", "updated_at", "user_code" },
                values: new object[,]
                {
                    { new Guid("11111111-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1990, 1, 1), "admin@learnable.edu.vn", "Admin System", "Other", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000001", "Admin", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "ADMIN001" },
                    { new Guid("22222222-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1985, 3, 12), "lecturer1@learnable.edu.vn", "Lecturer One", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000011", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0001" },
                    { new Guid("22222222-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1988, 7, 20), "lecturer2@learnable.edu.vn", "Lecturer Two", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000012", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0002" },
                    { new Guid("22222222-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1982, 11, 5), "lecturer3@learnable.edu.vn", "Lecturer Three", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000013", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0003" },
                    { new Guid("22222222-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1980, 2, 14), "lecturer4@learnable.edu.vn", "Lecturer Four", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000014", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0004" },
                    { new Guid("22222222-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1983, 6, 9), "lecturer5@learnable.edu.vn", "Lecturer Five", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000015", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0005" },
                    { new Guid("22222222-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1987, 10, 30), "lecturer6@learnable.edu.vn", "Lecturer Six", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000016", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0006" },
                    { new Guid("22222222-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1979, 4, 22), "lecturer7@learnable.edu.vn", "Lecturer Seven", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000017", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0007" },
                    { new Guid("22222222-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1990, 8, 3), "lecturer8@learnable.edu.vn", "Lecturer Eight", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000018", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0008" },
                    { new Guid("22222222-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1984, 12, 17), "lecturer9@learnable.edu.vn", "Lecturer Nine", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000019", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0009" },
                    { new Guid("22222222-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1986, 1, 25), "lecturer10@learnable.edu.vn", "Lecturer Ten", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000020", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0010" },
                    { new Guid("22222222-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(1981, 7, 11), "lecturer11@learnable.edu.vn", "Lecturer Eleven", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000021", "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LEC0011" },
                    { new Guid("33333333-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2003, 2, 1), "student1@learnable.edu.vn", "Dinh Van Noi", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000101", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1234" },
                    { new Guid("33333333-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2003, 4, 3), "student2@learnable.edu.vn", "Tran Quoc Toan", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000102", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1224" },
                    { new Guid("33333333-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2002, 6, 15), "student3@learnable.edu.vn", "Pasan Nguyen", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000103", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1237" },
                    { new Guid("33333333-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2003, 9, 22), "student4@learnable.edu.vn", "Ronal Do", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000104", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1245" },
                    { new Guid("33333333-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2004, 1, 30), "student5@learnable.edu.vn", "Ankara Messi", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000105", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1285" },
                    { new Guid("33333333-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2002, 12, 8), "student6@learnable.edu.vn", "Nguyen Van Muoi", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000106", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1184" },
                    { new Guid("33333333-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2003, 5, 17), "student7@learnable.edu.vn", "Great Alexander", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000107", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1214" },
                    { new Guid("33333333-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2004, 3, 25), "student8@learnable.edu.vn", "Nguyen Phuong Hang", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000108", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1431" },
                    { new Guid("33333333-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2003, 8, 11), "student9@learnable.edu.vn", "Donal Trump", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000109", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1291" },
                    { new Guid("33333333-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2002, 10, 2), "student10@learnable.edu.vn", "Student Ten", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000110", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1223" },
                    { new Guid("33333333-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2003, 11, 19), "student11@learnable.edu.vn", "Student Eleven", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000111", "Student", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE1299" }
                });

            migrationBuilder.InsertData(
                table: "department",
                columns: new[] { "department_id", "created_at", "department_code", "department_name", "description", "is_active", "updated_at" },
                values: new object[,]
                {
                    { new Guid("44444444-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE", "Software Engineering", "Software Engineering department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("44444444-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "IT", "Information Technology", "Information Technology department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("44444444-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "AI", "Artificial Intelligence", "Artificial Intelligence department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("44444444-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "IB", "International Business", "International Business department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("44444444-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "GD", "Graphic Design", "Graphic Design department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("44444444-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "MC", "Multimedia Communications", "Multimedia Communications department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("44444444-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "DS", "Data Science", "Data Science department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("44444444-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "CS", "Cyber Security", "Cyber Security department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("44444444-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "BA", "Business Administration", "Business Administration department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("44444444-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "DM", "Digital Marketing", "Digital Marketing department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("44444444-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LA", "Liberal Arts & Languages", "Liberal Arts & Languages department", true, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "semester",
                columns: new[] { "semester_id", "academic_year", "created_at", "end_date", "semester_code", "semester_name", "start_date", "status", "updated_at" },
                values: new object[,]
                {
                    { new Guid("dddddddd-0000-0000-0000-000000000001"), "2023-2024", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2024, 5, 3), "SP24", "Spring 2024", new DateOnly(2024, 1, 8), "Closed", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("dddddddd-0000-0000-0000-000000000002"), "2023-2024", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2024, 8, 30), "SU24", "Summer 2024", new DateOnly(2024, 5, 13), "Closed", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("dddddddd-0000-0000-0000-000000000003"), "2024-2025", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2024, 12, 27), "FA24", "Fall 2024", new DateOnly(2024, 9, 9), "Closed", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("dddddddd-0000-0000-0000-000000000004"), "2024-2025", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2025, 5, 2), "SP25", "Spring 2025", new DateOnly(2025, 1, 6), "Closed", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("dddddddd-0000-0000-0000-000000000005"), "2024-2025", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2025, 8, 29), "SU25", "Summer 2025", new DateOnly(2025, 5, 12), "Closed", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("dddddddd-0000-0000-0000-000000000006"), "2025-2026", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2025, 12, 26), "FA25", "Fall 2025", new DateOnly(2025, 9, 8), "Closed", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("dddddddd-0000-0000-0000-000000000007"), "2025-2026", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 5, 1), "SP26", "Spring 2026", new DateOnly(2026, 1, 5), "Closed", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("dddddddd-0000-0000-0000-000000000008"), "2025-2026", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 8, 28), "SU26", "Summer 2026", new DateOnly(2026, 5, 11), "Closed", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("dddddddd-0000-0000-0000-000000000009"), "2026-2027", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2026, 12, 25), "FA26", "Fall 2026", new DateOnly(2026, 9, 7), "Ongoing", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "semester",
                columns: new[] { "semester_id", "academic_year", "created_at", "end_date", "semester_code", "semester_name", "start_date", "updated_at" },
                values: new object[,]
                {
                    { new Guid("dddddddd-0000-0000-0000-000000000010"), "2026-2027", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2027, 5, 1), "SP27", "Spring 2027", new DateOnly(2027, 1, 4), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("dddddddd-0000-0000-0000-000000000011"), "2026-2027", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2027, 8, 27), "SU27", "Summer 2027", new DateOnly(2027, 5, 10), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "subject",
                columns: new[] { "subject_id", "created_at", "department_id", "description", "is_active", "subject_code", "subject_name_en", "subject_name_vi", "updated_at" },
                values: new object[,]
                {
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000045"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Introduction to Computer Science course", true, "CSI104", "Introduction to Computer Science", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000046"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Introduction to Computer Science course", true, "CSI105", "Introduction to Computer Science", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000047"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Calculus course", true, "MAC101", "Calculus", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000048"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Soft Skills course", true, "SSG104", "Soft Skills", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000049"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Soft Skills course", true, "SSG101", "Soft Skills", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000050"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Vovinam 1 course", true, "VOV114", "Vovinam 1", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000051"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Vovinam 2 course", true, "VOV124", "Vovinam 2", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000052"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Vovinam 3 course", true, "VOV134", "Vovinam 3", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000053"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "National Defense Education 1 course", true, "GDQ101", "National Defense Education 1", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000054"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "National Defense Education 2 course", true, "GDQ102", "National Defense Education 2", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000055"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "National Defense Education 3 course", true, "GDQ103", "National Defense Education 3", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000056"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "National Defense Education 4 course", true, "GDQ104", "National Defense Education 4", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000057"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Traditional Musical Instruments 1 course", true, "SST101", "Traditional Musical Instruments 1", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000058"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Traditional Musical Instruments 2 course", true, "SST102", "Traditional Musical Instruments 2", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000059"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Ho Chi Minh Thought course", true, "HOC101", "Ho Chi Minh Thought", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000060"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "History of the Communist Party of Vietnam course", true, "HCM201", "History of the Communist Party of Vietnam", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000061"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Marxist-Leninist Philosophy course", true, "MLN111", "Marxist-Leninist Philosophy", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000062"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Political Economy of Marxism-Leninism course", true, "MLN121", "Political Economy of Marxism-Leninism", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000063"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "On-the-Job Training 1 course", true, "OJT401", "On-the-Job Training 1", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000064"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "On-the-Job Training 2 course", true, "OJT402", "On-the-Job Training 2", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "lecturer_profile",
                columns: new[] { "lecturer_profile_id", "academic_rank", "bio", "created_at", "department_id", "hire_date", "office_room", "updated_at", "user_id", "user_role" },
                values: new object[,]
                {
                    { new Guid("88888888-0000-0000-0000-000000000001"), "Senior Lecturer", "Lecturer profile for senior lecturer.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), new DateOnly(2014, 8, 1), "A-101", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer" },
                    { new Guid("88888888-0000-0000-0000-000000000002"), "Lecturer", "Lecturer profile for lecturer.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000002"), new DateOnly(2018, 8, 1), "A-102", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer" },
                    { new Guid("88888888-0000-0000-0000-000000000003"), "Assistant Professor", "Lecturer profile for assistant professor.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000003"), new DateOnly(2016, 8, 1), "A-201", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer" },
                    { new Guid("88888888-0000-0000-0000-000000000004"), "Associate Professor", "Lecturer profile for associate professor.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000004"), new DateOnly(2011, 8, 1), "A-202", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer" },
                    { new Guid("88888888-0000-0000-0000-000000000005"), "Lecturer", "Lecturer profile for lecturer.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000005"), new DateOnly(2020, 8, 1), "B-101", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer" },
                    { new Guid("88888888-0000-0000-0000-000000000006"), "Senior Lecturer", "Lecturer profile for senior lecturer.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000006"), new DateOnly(2013, 8, 1), "B-102", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer" },
                    { new Guid("88888888-0000-0000-0000-000000000007"), "Lecturer", "Lecturer profile for lecturer.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000007"), new DateOnly(2019, 8, 1), "B-201", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer" },
                    { new Guid("88888888-0000-0000-0000-000000000008"), "Assistant Professor", "Lecturer profile for assistant professor.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000008"), new DateOnly(2017, 8, 1), "B-202", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer" },
                    { new Guid("88888888-0000-0000-0000-000000000009"), "Associate Professor", "Lecturer profile for associate professor.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000009"), new DateOnly(2009, 8, 1), "C-101", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), "Lecturer" },
                    { new Guid("88888888-0000-0000-0000-000000000010"), "Lecturer", "Lecturer profile for lecturer.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000010"), new DateOnly(2021, 8, 1), "C-102", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), "Lecturer" },
                    { new Guid("88888888-0000-0000-0000-000000000011"), "Senior Lecturer", "Lecturer profile for senior lecturer.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000011"), new DateOnly(2015, 8, 1), "C-201", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), "Lecturer" }
                });

            migrationBuilder.InsertData(
                table: "major",
                columns: new[] { "major_id", "created_at", "department_id", "description", "is_active", "major_code", "major_name", "updated_at" },
                values: new object[,]
                {
                    { new Guid("55555555-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Software Engineering major", true, "SE_SE", "Software Engineering", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("55555555-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000002"), "Information Assurance major", true, "IT_IA", "Information Assurance", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("55555555-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000003"), "Artificial Intelligence major", true, "AI_AI", "Artificial Intelligence", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("55555555-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000004"), "International Business Administration major", true, "IB_IBA", "International Business Administration", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("55555555-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000005"), "Graphic Design major", true, "GD_GD", "Graphic Design", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("55555555-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000006"), "Digital Media Production major", true, "MC_DMP", "Digital Media Production", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("55555555-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000007"), "Data Science major", true, "DS_DS", "Data Science", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("55555555-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000008"), "Cyber Security major", true, "CS_CSEC", "Cyber Security", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("55555555-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000009"), "Business Administration major", true, "BA_BA", "Business Administration", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("55555555-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000010"), "Digital Marketing major", true, "DM_DM", "Digital Marketing", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("55555555-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000011"), "English Studies major", true, "LA_ENG", "English Studies", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "subject",
                columns: new[] { "subject_id", "created_at", "department_id", "description", "is_active", "subject_code", "subject_name_en", "subject_name_vi", "updated_at" },
                values: new object[,]
                {
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Object-Oriented Programming course", true, "PRO192", "Object-Oriented Programming", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000002"), "Introduction to Databases course", true, "DBI202", "Introduction to Databases", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000003"), "Artificial Intelligence and Machine Learning course", true, "AIM301", "Artificial Intelligence and Machine Learning", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000004"), "International Business course", true, "IBP301", "International Business", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000005"), "Graphic Design course", true, "GRA301", "Graphic Design", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000006"), "Introduction to Multimedia Communication course", true, "MMC101", "Introduction to Multimedia Communication", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000007"), "Data Structures and Algorithms course", true, "CSD201", "Data Structures and Algorithms", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000008"), "Computer Networks course", true, "NWC203", "Computer Networks", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000009"), "Management Principles course", true, "MGM101", "Management Principles", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000010"), "Marketing Principles course", true, "MKT101", "Marketing Principles", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000011"), "Advanced Academic English course", true, "ENG302", "Advanced Academic English", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000012"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Programming Fundamentals course", true, "PRF192", "Programming Fundamentals", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000013"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Programming Fundamentals course", true, "PRF101", "Programming Fundamentals", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000014"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Discrete Mathematics course", true, "MAD101", "Discrete Mathematics", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000015"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000002"), "Computer Organization and Architecture course", true, "CEA201", "Computer Organization and Architecture", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000016"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000002"), "Operating Systems course", true, "OSG202", "Operating Systems", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000017"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Introduction to Software Engineering course", true, "SWE201c", "Introduction to Software Engineering", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000018"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Software Testing course", true, "SWR302", "Software Testing", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000019"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Basic Cross-Platform Application Programming with .NET course", true, "PRN211", "Basic Cross-Platform Application Programming with .NET", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000020"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), ".NET Web API Development course", true, "PRN221", ".NET Web API Development", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000021"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), ".NET Web Development course", true, "PRN231", ".NET Web Development", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000022"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Java Web Application Development course", true, "PRJ301", "Java Web Application Development", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000023"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Java Desktop Application Development course", true, "PRJ311", "Java Desktop Application Development", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000024"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000002"), "IT Ethics course", true, "ITE302c", "IT Ethics", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000025"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Software Requirement course", true, "SWE301", "Software Requirement", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000026"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000007"), "Advanced Algorithms course", true, "AAL301", "Advanced Algorithms", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000027"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000003"), "Applied Artificial Intelligence course", true, "AIW301", "Applied Artificial Intelligence", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000028"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000008"), "Advanced Computer Networks course", true, "NWC204", "Advanced Computer Networks", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000029"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Software Development Project course", true, "SWP391", "Software Development Project", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000030"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000001"), "Graduation Thesis course", true, "SWP490", "Graduation Thesis", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000031"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000009"), "Microeconomics course", true, "ECO111", "Microeconomics", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000032"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000009"), "Macroeconomics course", true, "ECO121", "Macroeconomics", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000033"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000009"), "Financial Accounting course", true, "ACC101", "Financial Accounting", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000034"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000009"), "Corporate Finance course", true, "FIN202", "Corporate Finance", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000035"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000009"), "Strategic Management course", true, "SSM301", "Strategic Management", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000036"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000009"), "Organizational Behavior course", true, "OBR301", "Organizational Behavior", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000037"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000009"), "Entrepreneurship course", true, "ENT301", "Entrepreneurship", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000038"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000011"), "Elementary English course", true, "ENG111", "Elementary English", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000039"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000011"), "Elementary Japanese course", true, "JAP111", "Elementary Japanese", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000040"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000011"), "Upper-Intermediate Japanese course", true, "JAP321", "Upper-Intermediate Japanese", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000041"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000011"), "Elementary Chinese course", true, "CHN111", "Elementary Chinese", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000042"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000011"), "Intermediate Chinese course", true, "CHN211", "Intermediate Chinese", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000043"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000011"), "Elementary Korean course", true, "KOR111", "Elementary Korean", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("aaaaaaaa-0000-0000-0000-000000000044"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("44444444-0000-0000-0000-000000000005"), "Advanced Graphic Design course", true, "GRA401", "Advanced Graphic Design", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "course_section",
                columns: new[] { "section_id", "capacity", "created_at", "lecturer_id", "lecturer_role", "section_code", "semester_id", "status", "subject_id" },
                values: new object[,]
                {
                    { new Guid("eeeeeeee-0000-0000-0000-000000000001"), (short)40, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", "PRO192-01", new Guid("dddddddd-0000-0000-0000-000000000001"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000001") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000002"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer", "DBI202-01", new Guid("dddddddd-0000-0000-0000-000000000002"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000002") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000003"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer", "AIM301-01", new Guid("dddddddd-0000-0000-0000-000000000003"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000003") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000004"), (short)40, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer", "IBP301-01", new Guid("dddddddd-0000-0000-0000-000000000004"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000004") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000005"), (short)25, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer", "GRA301-01", new Guid("dddddddd-0000-0000-0000-000000000005"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000005") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000006"), (short)25, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer", "MMC101-01", new Guid("dddddddd-0000-0000-0000-000000000006"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000006") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000007"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer", "CSD201-01", new Guid("dddddddd-0000-0000-0000-000000000007"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000007") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000008"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer", "NWC203-01", new Guid("dddddddd-0000-0000-0000-000000000008"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000008") }
                });

            migrationBuilder.InsertData(
                table: "course_section",
                columns: new[] { "section_id", "capacity", "created_at", "lecturer_id", "lecturer_role", "section_code", "semester_id", "subject_id" },
                values: new object[,]
                {
                    { new Guid("eeeeeeee-0000-0000-0000-000000000009"), (short)45, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), "Lecturer", "MGM101-01", new Guid("dddddddd-0000-0000-0000-000000000009"), new Guid("aaaaaaaa-0000-0000-0000-000000000009") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000010"), (short)40, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), "Lecturer", "MKT101-01", new Guid("dddddddd-0000-0000-0000-000000000010"), new Guid("aaaaaaaa-0000-0000-0000-000000000010") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000011"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), "Lecturer", "ENG302-01", new Guid("dddddddd-0000-0000-0000-000000000011"), new Guid("aaaaaaaa-0000-0000-0000-000000000011") }
                });

            migrationBuilder.InsertData(
                table: "course_section",
                columns: new[] { "section_id", "capacity", "created_at", "lecturer_id", "lecturer_role", "section_code", "semester_id", "status", "subject_id" },
                values: new object[,]
                {
                    { new Guid("eeeeeeee-0000-0000-0000-000000000012"), (short)45, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", "PRF192-01", new Guid("dddddddd-0000-0000-0000-000000000001"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000012") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000013"), (short)45, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer", "PRF101-01", new Guid("dddddddd-0000-0000-0000-000000000002"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000013") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000014"), (short)40, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer", "MAD101-01", new Guid("dddddddd-0000-0000-0000-000000000003"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000014") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000015"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer", "CEA201-01", new Guid("dddddddd-0000-0000-0000-000000000004"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000015") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000016"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer", "OSG202-01", new Guid("dddddddd-0000-0000-0000-000000000005"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000016") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000017"), (short)40, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer", "SWE201c-01", new Guid("dddddddd-0000-0000-0000-000000000006"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000017") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000018"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer", "SWR302-01", new Guid("dddddddd-0000-0000-0000-000000000007"), "Closed", new Guid("aaaaaaaa-0000-0000-0000-000000000018") }
                });

            migrationBuilder.InsertData(
                table: "course_section",
                columns: new[] { "section_id", "capacity", "created_at", "lecturer_id", "lecturer_role", "section_code", "semester_id", "subject_id" },
                values: new object[,]
                {
                    { new Guid("eeeeeeee-0000-0000-0000-000000000019"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer", "PRN211-01", new Guid("dddddddd-0000-0000-0000-000000000008"), new Guid("aaaaaaaa-0000-0000-0000-000000000019") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000020"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), "Lecturer", "PRN221-01", new Guid("dddddddd-0000-0000-0000-000000000009"), new Guid("aaaaaaaa-0000-0000-0000-000000000020") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000021"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), "Lecturer", "PRN231-01", new Guid("dddddddd-0000-0000-0000-000000000010"), new Guid("aaaaaaaa-0000-0000-0000-000000000021") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000022"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), "Lecturer", "PRJ301-01", new Guid("dddddddd-0000-0000-0000-000000000011"), new Guid("aaaaaaaa-0000-0000-0000-000000000022") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000023"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", "PRJ311-01", new Guid("dddddddd-0000-0000-0000-000000000001"), new Guid("aaaaaaaa-0000-0000-0000-000000000023") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000024"), (short)45, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer", "ITE302c-01", new Guid("dddddddd-0000-0000-0000-000000000002"), new Guid("aaaaaaaa-0000-0000-0000-000000000024") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000025"), (short)35, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer", "SWE301-01", new Guid("dddddddd-0000-0000-0000-000000000003"), new Guid("aaaaaaaa-0000-0000-0000-000000000025") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000026"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer", "AAL301-01", new Guid("dddddddd-0000-0000-0000-000000000004"), new Guid("aaaaaaaa-0000-0000-0000-000000000026") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000027"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer", "AIW301-01", new Guid("dddddddd-0000-0000-0000-000000000005"), new Guid("aaaaaaaa-0000-0000-0000-000000000027") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000028"), (short)30, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer", "NWC204-01", new Guid("dddddddd-0000-0000-0000-000000000006"), new Guid("aaaaaaaa-0000-0000-0000-000000000028") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000029"), (short)25, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer", "SWP391-01", new Guid("dddddddd-0000-0000-0000-000000000007"), new Guid("aaaaaaaa-0000-0000-0000-000000000029") },
                    { new Guid("eeeeeeee-0000-0000-0000-000000000030"), (short)25, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer", "SWP490-01", new Guid("dddddddd-0000-0000-0000-000000000008"), new Guid("aaaaaaaa-0000-0000-0000-000000000030") }
                });

            migrationBuilder.InsertData(
                table: "curriculum",
                columns: new[] { "curriculum_id", "approved_at", "approved_by", "created_at", "curriculum_code", "curriculum_name", "effective_from", "effective_to", "intake_year", "major_id", "status", "total_credits", "updated_at", "version" },
                values: new object[,]
                {
                    { new Guid("77777777-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("11111111-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "SE-K17", "Software Engineering Curriculum K17", new DateOnly(2021, 9, 1), null, (short)2021, new Guid("55555555-0000-0000-0000-000000000001"), "Active", (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("77777777-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("11111111-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "IT-K17", "Information Assurance Curriculum K17", new DateOnly(2021, 9, 1), null, (short)2021, new Guid("55555555-0000-0000-0000-000000000002"), "Active", (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("77777777-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("11111111-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "AI-K18", "Artificial Intelligence Curriculum K18", new DateOnly(2022, 9, 1), null, (short)2022, new Guid("55555555-0000-0000-0000-000000000003"), "Active", (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("77777777-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("11111111-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "IB-K18", "International Business Administration Curriculum K18", new DateOnly(2022, 9, 1), null, (short)2022, new Guid("55555555-0000-0000-0000-000000000004"), "Active", (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" }
                });

            migrationBuilder.InsertData(
                table: "curriculum",
                columns: new[] { "curriculum_id", "approved_at", "approved_by", "created_at", "curriculum_code", "curriculum_name", "effective_from", "effective_to", "intake_year", "major_id", "total_credits", "updated_at", "version" },
                values: new object[] { new Guid("77777777-0000-0000-0000-000000000005"), null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "GD-K19", "Graphic Design Curriculum K19", new DateOnly(2023, 9, 1), null, (short)2023, new Guid("55555555-0000-0000-0000-000000000005"), (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" });

            migrationBuilder.InsertData(
                table: "curriculum",
                columns: new[] { "curriculum_id", "approved_at", "approved_by", "created_at", "curriculum_code", "curriculum_name", "effective_from", "effective_to", "intake_year", "major_id", "status", "total_credits", "updated_at", "version" },
                values: new object[,]
                {
                    { new Guid("77777777-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("11111111-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "MC-K19", "Digital Media Production Curriculum K19", new DateOnly(2023, 9, 1), null, (short)2023, new Guid("55555555-0000-0000-0000-000000000006"), "Active", (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("77777777-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("11111111-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "DS-K19", "Data Science Curriculum K19", new DateOnly(2023, 9, 1), null, (short)2023, new Guid("55555555-0000-0000-0000-000000000007"), "Active", (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" }
                });

            migrationBuilder.InsertData(
                table: "curriculum",
                columns: new[] { "curriculum_id", "approved_at", "approved_by", "created_at", "curriculum_code", "curriculum_name", "effective_from", "effective_to", "intake_year", "major_id", "total_credits", "updated_at", "version" },
                values: new object[] { new Guid("77777777-0000-0000-0000-000000000008"), null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "CS-K20", "Cyber Security Curriculum K20", new DateOnly(2024, 9, 1), null, (short)2024, new Guid("55555555-0000-0000-0000-000000000008"), (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" });

            migrationBuilder.InsertData(
                table: "curriculum",
                columns: new[] { "curriculum_id", "approved_at", "approved_by", "created_at", "curriculum_code", "curriculum_name", "effective_from", "effective_to", "intake_year", "major_id", "status", "total_credits", "updated_at", "version" },
                values: new object[,]
                {
                    { new Guid("77777777-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("11111111-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "BA-K16", "Business Administration Curriculum K16", new DateOnly(2020, 9, 1), new DateOnly(2024, 9, 1), (short)2020, new Guid("55555555-0000-0000-0000-000000000009"), "Archived", (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("77777777-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("11111111-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "DM-K20", "Digital Marketing Curriculum K20", new DateOnly(2024, 9, 1), null, (short)2024, new Guid("55555555-0000-0000-0000-000000000010"), "Active", (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("77777777-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("11111111-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "LA-K16", "English Studies Curriculum K16", new DateOnly(2020, 9, 1), new DateOnly(2024, 9, 1), (short)2020, new Guid("55555555-0000-0000-0000-000000000011"), "Archived", (short)145, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" }
                });

            migrationBuilder.InsertData(
                table: "specialization",
                columns: new[] { "specialization_id", "created_at", "description", "is_active", "major_id", "specialization_code", "specialization_name", "updated_at" },
                values: new object[,]
                {
                    { new Guid("66666666-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Web Application Development track", true, new Guid("55555555-0000-0000-0000-000000000001"), "SE_WEB", "Web Application Development", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Network Security track", true, new Guid("55555555-0000-0000-0000-000000000002"), "IT_NET", "Network Security", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Machine Learning Engineering track", true, new Guid("55555555-0000-0000-0000-000000000003"), "AI_ML", "Machine Learning Engineering", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Global Trade Management track", true, new Guid("55555555-0000-0000-0000-000000000004"), "IB_GTM", "Global Trade Management", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Brand Identity Design track", true, new Guid("55555555-0000-0000-0000-000000000005"), "GD_BID", "Brand Identity Design", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Video Production track", true, new Guid("55555555-0000-0000-0000-000000000006"), "MC_VID", "Video Production", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Big Data Analytics track", true, new Guid("55555555-0000-0000-0000-000000000007"), "DS_BDA", "Big Data Analytics", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Penetration Testing track", true, new Guid("55555555-0000-0000-0000-000000000008"), "CS_PEN", "Penetration Testing", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Human Resource Management track", true, new Guid("55555555-0000-0000-0000-000000000009"), "BA_HRM", "Human Resource Management", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Social Media Marketing track", true, new Guid("55555555-0000-0000-0000-000000000010"), "DM_SMM", "Social Media Marketing", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("66666666-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Translation & Interpretation track", true, new Guid("55555555-0000-0000-0000-000000000011"), "LA_TRI", "Translation & Interpretation", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "syllabus",
                columns: new[] { "syllabus_id", "author_role", "created_at", "created_by", "is_active", "subject_id", "syllabus_code", "syllabus_name", "updated_at", "version" },
                values: new object[,]
                {
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000001"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000001"), "PRO192-SYL-V1", "Object-Oriented Programming Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000002"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000002"), "DBI202-SYL-V1", "Introduction to Databases Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000003"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000003"), "AIM301-SYL-V1", "Artificial Intelligence and Machine Learning Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000004"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000004"), "IBP301-SYL-V1", "International Business Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000005"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000005"), "GRA301-SYL-V1", "Graphic Design Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000006"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000006"), "MMC101-SYL-V1", "Introduction to Multimedia Communication Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000007"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000007"), "CSD201-SYL-V1", "Data Structures and Algorithms Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000008"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000008"), "NWC203-SYL-V1", "Computer Networks Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000009"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000009"), "MGM101-SYL-V1", "Management Principles Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000010"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000010"), "MKT101-SYL-V1", "Marketing Principles Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000011"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000011"), "ENG302-SYL-V1", "Advanced Academic English Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000012"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000012"), "PRF192-SYL-V1", "Programming Fundamentals Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000013"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000013"), "PRF101-SYL-V1", "Programming Fundamentals Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000014"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000014"), "MAD101-SYL-V1", "Discrete Mathematics Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000015"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000015"), "CEA201-SYL-V1", "Computer Organization and Architecture Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000016"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000016"), "OSG202-SYL-V1", "Operating Systems Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000017"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000017"), "SWE201c-SYL-V1", "Introduction to Software Engineering Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000018"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000018"), "SWR302-SYL-V1", "Software Testing Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000019"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000019"), "PRN211-SYL-V1", "Basic Cross-Platform Application Programming with .NET Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000020"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000020"), "PRN221-SYL-V1", ".NET Web API Development Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000021"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000021"), "PRN231-SYL-V1", ".NET Web Development Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000022"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000022"), "PRJ301-SYL-V1", "Java Web Application Development Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000023"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000023"), "PRJ311-SYL-V1", "Java Desktop Application Development Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000024"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000024"), "ITE302c-SYL-V1", "IT Ethics Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000025"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000025"), "SWE301-SYL-V1", "Software Requirement Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000026"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000026"), "AAL301-SYL-V1", "Advanced Algorithms Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000027"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000027"), "AIW301-SYL-V1", "Applied Artificial Intelligence Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000028"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000028"), "NWC204-SYL-V1", "Advanced Computer Networks Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000029"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000029"), "SWP391-SYL-V1", "Software Development Project Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" },
                    { new Guid("bbbbbbbb-0000-0000-0000-000000000030"), "Lecturer", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), true, new Guid("aaaaaaaa-0000-0000-0000-000000000030"), "SWP490-SYL-V1", "Graduation Thesis Syllabus", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.0" }
                });

            migrationBuilder.InsertData(
                table: "student_profile",
                columns: new[] { "student_profile_id", "created_at", "current_semester", "curriculum_id", "intake_year", "major_id", "specialization_id", "updated_at", "user_id" },
                values: new object[,]
                {
                    { new Guid("99999999-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)8, new Guid("77777777-0000-0000-0000-000000000001"), (short)2021, new Guid("55555555-0000-0000-0000-000000000001"), new Guid("66666666-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000001") },
                    { new Guid("99999999-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)8, new Guid("77777777-0000-0000-0000-000000000002"), (short)2021, new Guid("55555555-0000-0000-0000-000000000002"), new Guid("66666666-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000002") },
                    { new Guid("99999999-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)6, new Guid("77777777-0000-0000-0000-000000000003"), (short)2022, new Guid("55555555-0000-0000-0000-000000000003"), new Guid("66666666-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000003") },
                    { new Guid("99999999-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)6, new Guid("77777777-0000-0000-0000-000000000004"), (short)2022, new Guid("55555555-0000-0000-0000-000000000004"), new Guid("66666666-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000004") }
                });

            migrationBuilder.InsertData(
                table: "student_profile",
                columns: new[] { "student_profile_id", "created_at", "current_semester", "curriculum_id", "enrollment_status", "intake_year", "major_id", "specialization_id", "updated_at", "user_id" },
                values: new object[] { new Guid("99999999-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)4, new Guid("77777777-0000-0000-0000-000000000005"), "Reserved", (short)2023, new Guid("55555555-0000-0000-0000-000000000005"), new Guid("66666666-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000005") });

            migrationBuilder.InsertData(
                table: "student_profile",
                columns: new[] { "student_profile_id", "created_at", "current_semester", "curriculum_id", "intake_year", "major_id", "specialization_id", "updated_at", "user_id" },
                values: new object[,]
                {
                    { new Guid("99999999-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)4, new Guid("77777777-0000-0000-0000-000000000006"), (short)2023, new Guid("55555555-0000-0000-0000-000000000006"), new Guid("66666666-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000006") },
                    { new Guid("99999999-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)4, new Guid("77777777-0000-0000-0000-000000000007"), (short)2023, new Guid("55555555-0000-0000-0000-000000000007"), new Guid("66666666-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000007") },
                    { new Guid("99999999-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, new Guid("77777777-0000-0000-0000-000000000008"), (short)2024, new Guid("55555555-0000-0000-0000-000000000008"), new Guid("66666666-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000008") }
                });

            migrationBuilder.InsertData(
                table: "student_profile",
                columns: new[] { "student_profile_id", "created_at", "current_semester", "curriculum_id", "enrollment_status", "intake_year", "major_id", "specialization_id", "updated_at", "user_id" },
                values: new object[] { new Guid("99999999-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)9, new Guid("77777777-0000-0000-0000-000000000009"), "Graduated", (short)2020, new Guid("55555555-0000-0000-0000-000000000009"), new Guid("66666666-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000009") });

            migrationBuilder.InsertData(
                table: "student_profile",
                columns: new[] { "student_profile_id", "created_at", "current_semester", "curriculum_id", "intake_year", "major_id", "specialization_id", "updated_at", "user_id" },
                values: new object[] { new Guid("99999999-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, new Guid("77777777-0000-0000-0000-000000000010"), (short)2024, new Guid("55555555-0000-0000-0000-000000000010"), new Guid("66666666-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000010") });

            migrationBuilder.InsertData(
                table: "student_profile",
                columns: new[] { "student_profile_id", "created_at", "current_semester", "curriculum_id", "enrollment_status", "intake_year", "major_id", "specialization_id", "updated_at", "user_id" },
                values: new object[] { new Guid("99999999-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)9, new Guid("77777777-0000-0000-0000-000000000011"), "Graduated", (short)2020, new Guid("55555555-0000-0000-0000-000000000011"), new Guid("66666666-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("33333333-0000-0000-0000-000000000011") });

            migrationBuilder.InsertData(
                table: "topic",
                columns: new[] { "topic_id", "created_at", "description", "display_order", "is_active", "subject_id", "syllabus_id", "topic_code", "topic_name", "updated_at" },
                values: new object[,]
                {
                    { new Guid("cccccccc-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Object-Oriented Programming", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000001"), new Guid("bbbbbbbb-0000-0000-0000-000000000001"), "T1", "Introduction to Object-Oriented Programming", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Introduction to Databases", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000002"), new Guid("bbbbbbbb-0000-0000-0000-000000000002"), "T1", "Introduction to Introduction to Databases", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Artificial Intelligence and Machine Learning", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000003"), new Guid("bbbbbbbb-0000-0000-0000-000000000003"), "T1", "Introduction to Artificial Intelligence and Machine Learning", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for International Business", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000004"), new Guid("bbbbbbbb-0000-0000-0000-000000000004"), "T1", "Introduction to International Business", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Graphic Design", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000005"), new Guid("bbbbbbbb-0000-0000-0000-000000000005"), "T1", "Introduction to Graphic Design", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Introduction to Multimedia Communication", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000006"), new Guid("bbbbbbbb-0000-0000-0000-000000000006"), "T1", "Introduction to Introduction to Multimedia Communication", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Data Structures and Algorithms", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000007"), new Guid("bbbbbbbb-0000-0000-0000-000000000007"), "T1", "Introduction to Data Structures and Algorithms", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Computer Networks", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000008"), new Guid("bbbbbbbb-0000-0000-0000-000000000008"), "T1", "Introduction to Computer Networks", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Management Principles", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000009"), new Guid("bbbbbbbb-0000-0000-0000-000000000009"), "T1", "Introduction to Management Principles", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Marketing Principles", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000010"), new Guid("bbbbbbbb-0000-0000-0000-000000000010"), "T1", "Introduction to Marketing Principles", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Advanced Academic English", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000011"), new Guid("bbbbbbbb-0000-0000-0000-000000000011"), "T1", "Introduction to Advanced Academic English", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000012"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Programming Fundamentals", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000012"), new Guid("bbbbbbbb-0000-0000-0000-000000000012"), "T1", "Introduction to Programming Fundamentals", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000013"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Programming Fundamentals", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000013"), new Guid("bbbbbbbb-0000-0000-0000-000000000013"), "T1", "Introduction to Programming Fundamentals", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000014"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Discrete Mathematics", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000014"), new Guid("bbbbbbbb-0000-0000-0000-000000000014"), "T1", "Introduction to Discrete Mathematics", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000015"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Computer Organization and Architecture", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000015"), new Guid("bbbbbbbb-0000-0000-0000-000000000015"), "T1", "Introduction to Computer Organization and Architecture", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000016"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Operating Systems", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000016"), new Guid("bbbbbbbb-0000-0000-0000-000000000016"), "T1", "Introduction to Operating Systems", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000017"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Introduction to Software Engineering", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000017"), new Guid("bbbbbbbb-0000-0000-0000-000000000017"), "T1", "Introduction to Introduction to Software Engineering", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000018"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Software Testing", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000018"), new Guid("bbbbbbbb-0000-0000-0000-000000000018"), "T1", "Introduction to Software Testing", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000019"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Basic Cross-Platform Application Programming with .NET", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000019"), new Guid("bbbbbbbb-0000-0000-0000-000000000019"), "T1", "Introduction to Basic Cross-Platform Application Programming with .NET", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000020"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for .NET Web API Development", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000020"), new Guid("bbbbbbbb-0000-0000-0000-000000000020"), "T1", "Introduction to .NET Web API Development", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000021"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for .NET Web Development", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000021"), new Guid("bbbbbbbb-0000-0000-0000-000000000021"), "T1", "Introduction to .NET Web Development", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000022"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Java Web Application Development", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000022"), new Guid("bbbbbbbb-0000-0000-0000-000000000022"), "T1", "Introduction to Java Web Application Development", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000023"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Java Desktop Application Development", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000023"), new Guid("bbbbbbbb-0000-0000-0000-000000000023"), "T1", "Introduction to Java Desktop Application Development", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000024"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for IT Ethics", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000024"), new Guid("bbbbbbbb-0000-0000-0000-000000000024"), "T1", "Introduction to IT Ethics", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000025"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Software Requirement", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000025"), new Guid("bbbbbbbb-0000-0000-0000-000000000025"), "T1", "Introduction to Software Requirement", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000026"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Advanced Algorithms", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000026"), new Guid("bbbbbbbb-0000-0000-0000-000000000026"), "T1", "Introduction to Advanced Algorithms", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000027"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Applied Artificial Intelligence", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000027"), new Guid("bbbbbbbb-0000-0000-0000-000000000027"), "T1", "Introduction to Applied Artificial Intelligence", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000028"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Advanced Computer Networks", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000028"), new Guid("bbbbbbbb-0000-0000-0000-000000000028"), "T1", "Introduction to Advanced Computer Networks", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000029"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Software Development Project", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000029"), new Guid("bbbbbbbb-0000-0000-0000-000000000029"), "T1", "Introduction to Software Development Project", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("cccccccc-0000-0000-0000-000000000030"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Overview topic for Graduation Thesis", (short)1, true, new Guid("aaaaaaaa-0000-0000-0000-000000000030"), new Guid("bbbbbbbb-0000-0000-0000-000000000030"), "T1", "Introduction to Graduation Thesis", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "is_indexed", "is_tts_ready", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "status", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[,]
                {
                    { new Guid("ffffffff-0000-0000-0000-000000000001"), "Primary learning material for Object-Oriented Programming", "pro192-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/pro192-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Object-Oriented Programming.", 40, "Published", "Object-Oriented Programming - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000002"), "Primary learning material for Introduction to Databases", "dbi202-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/dbi202-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Introduction to Databases.", 40, "Published", "Introduction to Databases - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000003"), "Primary learning material for Artificial Intelligence and Machine Learning", "aim301-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/aim301-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Artificial Intelligence and Machine Learning.", 40, "Published", "Artificial Intelligence and Machine Learning - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000004"), "Primary learning material for International Business", "ibp301-material.docx", 2048000L, "https://cdn.learnable.edu.vn/materials/ibp301-material.docx", true, true, "DOCX", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "Done", "Extracted text for International Business.", null, "Published", "International Business - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer" }
                });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[,]
                {
                    { new Guid("ffffffff-0000-0000-0000-000000000005"), "Primary learning material for Graphic Design", "gra301-material.png", 2048000L, "https://cdn.learnable.edu.vn/materials/gra301-material.png", "IMAGE", "image/png", "NotRequired", null, null, "Graphic Design - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000006"), "Primary learning material for Introduction to Multimedia Communication", "mmc101-material.mp3", 2048000L, "https://cdn.learnable.edu.vn/materials/mmc101-material.mp3", "AUDIO", "audio/mpeg", "NotRequired", null, null, "Introduction to Multimedia Communication - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer" }
                });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "is_indexed", "is_tts_ready", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "status", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[] { new Guid("ffffffff-0000-0000-0000-000000000007"), "Primary learning material for Data Structures and Algorithms", "csd201-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/csd201-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Data Structures and Algorithms.", 40, "Published", "Data Structures and Algorithms - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer" });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "is_indexed", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "status", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[] { new Guid("ffffffff-0000-0000-0000-000000000008"), "Primary learning material for Computer Networks", "nwc203-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/nwc203-material.pdf", true, "PDF", "application/pdf", "Processing", null, 40, "Published", "Computer Networks - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer" });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "is_indexed", "is_tts_ready", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "status", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[] { new Guid("ffffffff-0000-0000-0000-000000000009"), "Primary learning material for Management Principles", "mgm101-material.docx", 2048000L, "https://cdn.learnable.edu.vn/materials/mgm101-material.docx", true, true, "DOCX", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "Done", "Extracted text for Management Principles.", null, "Published", "Management Principles - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), "Lecturer" });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "is_indexed", "material_type", "mime_type", "ocr_text", "page_count", "status", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[] { new Guid("ffffffff-0000-0000-0000-000000000010"), "Primary learning material for Marketing Principles", "mkt101-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/mkt101-material.pdf", true, "PDF", "application/pdf", null, 40, "Published", "Marketing Principles - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), "Lecturer" });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "is_indexed", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "status", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[] { new Guid("ffffffff-0000-0000-0000-000000000011"), "Primary learning material for Advanced Academic English", "eng302-material.txt", 2048000L, "https://cdn.learnable.edu.vn/materials/eng302-material.txt", true, "TEXT", "text/plain", "NotRequired", null, null, "Published", "Advanced Academic English - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), "Lecturer" });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "is_indexed", "is_tts_ready", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "status", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[,]
                {
                    { new Guid("ffffffff-0000-0000-0000-000000000012"), "Primary learning material for Programming Fundamentals", "prf192-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/prf192-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Programming Fundamentals.", 40, "Published", "Programming Fundamentals - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000012"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000013"), "Primary learning material for Programming Fundamentals", "prf101-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/prf101-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Programming Fundamentals.", 40, "Published", "Programming Fundamentals - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000013"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000014"), "Primary learning material for Discrete Mathematics", "mad101-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/mad101-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Discrete Mathematics.", 40, "Published", "Discrete Mathematics - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000014"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000015"), "Primary learning material for Computer Organization and Architecture", "cea201-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/cea201-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Computer Organization and Architecture.", 40, "Published", "Computer Organization and Architecture - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000015"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000016"), "Primary learning material for Operating Systems", "osg202-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/osg202-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Operating Systems.", 40, "Published", "Operating Systems - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000016"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000017"), "Primary learning material for Introduction to Software Engineering", "swe201c-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/swe201c-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Introduction to Software Engineering.", 40, "Published", "Introduction to Software Engineering - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000017"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer" }
                });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "is_indexed", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "status", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[] { new Guid("ffffffff-0000-0000-0000-000000000018"), "Primary learning material for Software Testing", "swr302-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/swr302-material.pdf", true, "PDF", "application/pdf", "Processing", null, 40, "Published", "Software Testing - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000018"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer" });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "is_indexed", "is_tts_ready", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "status", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[,]
                {
                    { new Guid("ffffffff-0000-0000-0000-000000000019"), "Primary learning material for Basic Cross-Platform Application Programming with .NET", "prn211-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/prn211-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Basic Cross-Platform Application Programming with .NET.", 40, "Published", "Basic Cross-Platform Application Programming with .NET - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000019"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000020"), "Primary learning material for .NET Web API Development", "prn221-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/prn221-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for .NET Web API Development.", 40, "Published", ".NET Web API Development - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000020"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), "Lecturer" }
                });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "material_type", "mime_type", "ocr_text", "page_count", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[] { new Guid("ffffffff-0000-0000-0000-000000000021"), "Primary learning material for .NET Web Development", "prn231-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/prn231-material.pdf", "PDF", "application/pdf", null, 40, ".NET Web Development - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000021"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), "Lecturer" });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "is_indexed", "is_tts_ready", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "status", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[,]
                {
                    { new Guid("ffffffff-0000-0000-0000-000000000022"), "Primary learning material for Java Web Application Development", "prj301-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/prj301-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Java Web Application Development.", 40, "Published", "Java Web Application Development - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000022"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000023"), "Primary learning material for Java Desktop Application Development", "prj311-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/prj311-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Java Desktop Application Development.", 40, "Published", "Java Desktop Application Development - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000023"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000024"), "Primary learning material for IT Ethics", "ite302c-material.docx", 2048000L, "https://cdn.learnable.edu.vn/materials/ite302c-material.docx", true, true, "DOCX", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "Done", "Extracted text for IT Ethics.", null, "Published", "IT Ethics - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000024"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000025"), "Primary learning material for Software Requirement", "swe301-material.docx", 2048000L, "https://cdn.learnable.edu.vn/materials/swe301-material.docx", true, true, "DOCX", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "Done", "Extracted text for Software Requirement.", null, "Published", "Software Requirement - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000025"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000026"), "Primary learning material for Advanced Algorithms", "aal301-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/aal301-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Advanced Algorithms.", 40, "Published", "Advanced Algorithms - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000026"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000027"), "Primary learning material for Applied Artificial Intelligence", "aiw301-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/aiw301-material.pdf", true, true, "PDF", "application/pdf", "Done", "Extracted text for Applied Artificial Intelligence.", 40, "Published", "Applied Artificial Intelligence - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000027"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer" }
                });

            migrationBuilder.InsertData(
                table: "learning_material",
                columns: new[] { "material_id", "description", "file_name", "file_size_bytes", "file_url", "material_type", "mime_type", "ocr_status", "ocr_text", "page_count", "title", "topic_id", "updated_at", "uploaded_at", "uploaded_by", "uploader_role" },
                values: new object[,]
                {
                    { new Guid("ffffffff-0000-0000-0000-000000000028"), "Primary learning material for Advanced Computer Networks", "nwc204-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/nwc204-material.pdf", "PDF", "application/pdf", "Processing", null, 40, "Advanced Computer Networks - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000028"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000029"), "Primary learning material for Software Development Project", "swp391-material.docx", 2048000L, "https://cdn.learnable.edu.vn/materials/swp391-material.docx", "DOCX", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "NotRequired", null, null, "Software Development Project - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000029"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer" },
                    { new Guid("ffffffff-0000-0000-0000-000000000030"), "Primary learning material for Graduation Thesis", "swp490-material.pdf", 2048000L, "https://cdn.learnable.edu.vn/materials/swp490-material.pdf", "PDF", "application/pdf", "NotRequired", null, 40, "Graduation Thesis - Lecture Material", new Guid("cccccccc-0000-0000-0000-000000000030"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer" }
                });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "difficulty", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000001"), null, "Which OOP principle allows a subclass to provide a specific implementation of a method already defined in its superclass?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000002"), null, "Which SQL clause is used to filter the rows returned by a query?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "difficulty", "question_type", "status", "topic_id", "updated_at" },
                values: new object[,]
                {
                    { new Guid("12121212-0000-0000-0000-000000000003"), null, "Which of the following are supervised learning algorithms?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer", 1.00m, "Medium", "Multiple", "Active", new Guid("cccccccc-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000004"), null, "Which document governs tariffs between WTO member states?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer", 1.00m, "Hard", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "question_type", "status", "topic_id", "updated_at" },
                values: new object[,]
                {
                    { new Guid("12121212-0000-0000-0000-000000000005"), null, "Which principle relates to visual hierarchy in a design layout?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000006"), null, "Which transition type is most common in narrative video editing?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "difficulty", "question_type", "status", "topic_id", "updated_at" },
                values: new object[,]
                {
                    { new Guid("12121212-0000-0000-0000-000000000007"), null, "Which data structure retrieves elements in Last-In-First-Out (LIFO) order?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000008"), null, "Which of the following are valid network topologies?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer", 1.00m, "Medium", "Multiple", "Active", new Guid("cccccccc-0000-0000-0000-000000000008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000009"), null, "Which management function involves setting organizational goals?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "difficulty", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000010"), null, "Which metric measures the return on a digital marketing campaign?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "question_type", "status", "topic_id", "updated_at" },
                values: new object[,]
                {
                    { new Guid("12121212-0000-0000-0000-000000000011"), null, "Which technique improves fluency in spoken business English?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000012"), null, "Which control structure repeats a block of code while a condition remains true?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000012"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000013"), null, "Which data type stores a single character in C?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000013"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "difficulty", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000014"), null, "Which structure represents a set of objects with directed connections between pairs?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000014"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000015"), null, "Which unit of the CPU performs arithmetic and logical operations?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000015"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "difficulty", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000016"), null, "Which scheduling algorithm assigns the CPU to the process with the shortest expected run time?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000016"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000017"), null, "Which software development model progresses linearly through distinct phases without revisiting earlier ones?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000017"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "difficulty", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000018"), null, "Which testing technique verifies code without executing the program?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000018"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000019"), null, "Which .NET runtime enables building applications that run on Windows, macOS, and Linux?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000019"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "difficulty", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000020"), null, "Which HTTP method is idempotent and used to update an existing resource entirely?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000009"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000020"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "question_type", "status", "topic_id", "updated_at" },
                values: new object[,]
                {
                    { new Guid("12121212-0000-0000-0000-000000000021"), null, "Which ASP.NET Core pattern separates an application into Model, View, and Controller components?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000010"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000021"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000022"), null, "Which Java technology is used to generate dynamic web pages on the server side?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000011"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000022"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000023"), null, "Which Java library provides components for building desktop graphical user interfaces?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000023"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000024"), null, "Which principle requires IT professionals to protect user data from unauthorized access?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000002"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000024"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "difficulty", "question_type", "status", "topic_id", "updated_at" },
                values: new object[,]
                {
                    { new Guid("12121212-0000-0000-0000-000000000025"), null, "Which document formally captures what a system must do from the user's perspective?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000003"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000025"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000026"), null, "What is the time complexity of binary search on a sorted array of n elements?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000004"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000026"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000027"), null, "Which AI technique enables a system to improve performance through experience without explicit reprogramming?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000005"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000027"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000028"), null, "Which technology allows multiple virtual networks to run isolated on the same physical network?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000006"), "Lecturer", 1.00m, "Hard", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000028"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("12121212-0000-0000-0000-000000000029"), null, "Which project artifact tracks and prioritizes remaining work items in Agile development?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000007"), "Lecturer", 1.00m, "Medium", "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000029"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "audio_hint_text", "content", "created_at", "created_by", "creator_role", "default_score", "question_type", "status", "topic_id", "updated_at" },
                values: new object[] { new Guid("12121212-0000-0000-0000-000000000030"), null, "Which section of a thesis summarizes the research problem, methodology, and key findings?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000008"), "Lecturer", 1.00m, "Single", "Active", new Guid("cccccccc-0000-0000-0000-000000000030"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "is_correct", "question_id" },
                values: new object[] { new Guid("34343434-0000-0000-0000-000000000001"), "Method Overriding", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)1, true, new Guid("12121212-0000-0000-0000-000000000001") });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "question_id" },
                values: new object[,]
                {
                    { new Guid("34343434-0000-0000-0000-000000000002"), "Method Overloading", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, new Guid("12121212-0000-0000-0000-000000000001") },
                    { new Guid("34343434-0000-0000-0000-000000000003"), "Encapsulation", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)3, new Guid("12121212-0000-0000-0000-000000000001") }
                });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "is_correct", "question_id" },
                values: new object[] { new Guid("34343434-0000-0000-0000-000000000004"), "WHERE", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)1, true, new Guid("12121212-0000-0000-0000-000000000002") });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "question_id" },
                values: new object[,]
                {
                    { new Guid("34343434-0000-0000-0000-000000000005"), "ORDER BY", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, new Guid("12121212-0000-0000-0000-000000000002") },
                    { new Guid("34343434-0000-0000-0000-000000000006"), "GROUP BY", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)3, new Guid("12121212-0000-0000-0000-000000000002") }
                });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "is_correct", "question_id" },
                values: new object[,]
                {
                    { new Guid("34343434-0000-0000-0000-000000000007"), "Linear Regression", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)1, true, new Guid("12121212-0000-0000-0000-000000000003") },
                    { new Guid("34343434-0000-0000-0000-000000000008"), "Decision Tree Classification", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, true, new Guid("12121212-0000-0000-0000-000000000003") }
                });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "question_id" },
                values: new object[] { new Guid("34343434-0000-0000-0000-000000000009"), "K-Means Clustering", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)3, new Guid("12121212-0000-0000-0000-000000000003") });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "is_correct", "question_id" },
                values: new object[] { new Guid("34343434-0000-0000-0000-000000000010"), "General Agreement on Tariffs and Trade (GATT)", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)1, true, new Guid("12121212-0000-0000-0000-000000000004") });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "question_id" },
                values: new object[,]
                {
                    { new Guid("34343434-0000-0000-0000-000000000011"), "Kyoto Protocol", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, new Guid("12121212-0000-0000-0000-000000000004") },
                    { new Guid("34343434-0000-0000-0000-000000000012"), "World Health Organization (WHO) Charter", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)3, new Guid("12121212-0000-0000-0000-000000000004") }
                });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "is_correct", "question_id" },
                values: new object[] { new Guid("34343434-0000-0000-0000-000000000013"), "Contrast", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)1, true, new Guid("12121212-0000-0000-0000-000000000005") });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "question_id" },
                values: new object[,]
                {
                    { new Guid("34343434-0000-0000-0000-000000000014"), "File compression", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, new Guid("12121212-0000-0000-0000-000000000005") },
                    { new Guid("34343434-0000-0000-0000-000000000015"), "Network latency", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)3, new Guid("12121212-0000-0000-0000-000000000005") }
                });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "is_correct", "question_id" },
                values: new object[] { new Guid("34343434-0000-0000-0000-000000000016"), "Straight Cut", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)1, true, new Guid("12121212-0000-0000-0000-000000000006") });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "question_id" },
                values: new object[,]
                {
                    { new Guid("34343434-0000-0000-0000-000000000017"), "Wipe", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, new Guid("12121212-0000-0000-0000-000000000006") },
                    { new Guid("34343434-0000-0000-0000-000000000018"), "Iris", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)3, new Guid("12121212-0000-0000-0000-000000000006") }
                });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "is_correct", "question_id" },
                values: new object[] { new Guid("34343434-0000-0000-0000-000000000019"), "Stack", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)1, true, new Guid("12121212-0000-0000-0000-000000000007") });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "question_id" },
                values: new object[,]
                {
                    { new Guid("34343434-0000-0000-0000-000000000020"), "Queue", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, new Guid("12121212-0000-0000-0000-000000000007") },
                    { new Guid("34343434-0000-0000-0000-000000000021"), "Linked List", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)3, new Guid("12121212-0000-0000-0000-000000000007") }
                });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "is_correct", "question_id" },
                values: new object[,]
                {
                    { new Guid("34343434-0000-0000-0000-000000000022"), "Star Topology", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)1, true, new Guid("12121212-0000-0000-0000-000000000008") },
                    { new Guid("34343434-0000-0000-0000-000000000023"), "Bus Topology", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, true, new Guid("12121212-0000-0000-0000-000000000008") }
                });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "question_id" },
                values: new object[] { new Guid("34343434-0000-0000-0000-000000000024"), "Encryption Algorithm", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)3, new Guid("12121212-0000-0000-0000-000000000008") });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "is_correct", "question_id" },
                values: new object[] { new Guid("34343434-0000-0000-0000-000000000025"), "Planning", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)1, true, new Guid("12121212-0000-0000-0000-000000000009") });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "question_id" },
                values: new object[,]
                {
                    { new Guid("34343434-0000-0000-0000-000000000026"), "Controlling", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, new Guid("12121212-0000-0000-0000-000000000009") },
                    { new Guid("34343434-0000-0000-0000-000000000027"), "Staffing", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)3, new Guid("12121212-0000-0000-0000-000000000009") }
                });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "is_correct", "question_id" },
                values: new object[] { new Guid("34343434-0000-0000-0000-000000000028"), "Return on Investment (ROI)", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)1, true, new Guid("12121212-0000-0000-0000-000000000010") });

            migrationBuilder.InsertData(
                table: "question_option",
                columns: new[] { "option_id", "content", "created_at", "display_order", "question_id" },
                values: new object[,]
                {
                    { new Guid("34343434-0000-0000-0000-000000000029"), "Bounce Rate", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)2, new Guid("12121212-0000-0000-0000-000000000010") },
                    { new Guid("34343434-0000-0000-0000-000000000030"), "Page Load Time", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), (short)3, new Guid("12121212-0000-0000-0000-000000000010") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_app_user_email",
                table: "app_user",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_app_user_role",
                table: "app_user",
                column: "role");

            migrationBuilder.CreateIndex(
                name: "IX_app_user_user_code",
                table: "app_user",
                column: "user_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_course_section_lecturer_id_lecturer_role",
                table: "course_section",
                columns: new[] { "lecturer_id", "lecturer_role" });

            migrationBuilder.CreateIndex(
                name: "IX_course_section_semester_id_section_code",
                table: "course_section",
                columns: new[] { "semester_id", "section_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_course_section_subject_id",
                table: "course_section",
                column: "subject_id");

            migrationBuilder.CreateIndex(
                name: "IX_curriculum_approved_by",
                table: "curriculum",
                column: "approved_by");

            migrationBuilder.CreateIndex(
                name: "IX_curriculum_curriculum_code",
                table: "curriculum",
                column: "curriculum_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_curriculum_major_id",
                table: "curriculum",
                column: "major_id");

            migrationBuilder.CreateIndex(
                name: "IX_department_department_code",
                table: "department",
                column: "department_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_learning_material_topic_id",
                table: "learning_material",
                column: "topic_id");

            migrationBuilder.CreateIndex(
                name: "IX_learning_material_uploaded_by",
                table: "learning_material",
                column: "uploaded_by");

            migrationBuilder.CreateIndex(
                name: "IX_learning_material_uploaded_by_uploader_role",
                table: "learning_material",
                columns: new[] { "uploaded_by", "uploader_role" });

            migrationBuilder.CreateIndex(
                name: "IX_lecturer_profile_department_id",
                table: "lecturer_profile",
                column: "department_id");

            migrationBuilder.CreateIndex(
                name: "IX_lecturer_profile_user_id",
                table: "lecturer_profile",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lecturer_profile_user_id_user_role",
                table: "lecturer_profile",
                columns: new[] { "user_id", "user_role" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_major_department_id",
                table: "major",
                column: "department_id");

            migrationBuilder.CreateIndex(
                name: "IX_major_major_code",
                table: "major",
                column: "major_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_question_created_by_creator_role",
                table: "question",
                columns: new[] { "created_by", "creator_role" });

            migrationBuilder.CreateIndex(
                name: "IX_question_topic_id",
                table: "question",
                column: "topic_id");

            migrationBuilder.CreateIndex(
                name: "IX_question_option_question_id",
                table: "question_option",
                column: "question_id");

            migrationBuilder.CreateIndex(
                name: "IX_question_option_question_id_display_order",
                table: "question_option",
                columns: new[] { "question_id", "display_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_semester_semester_code",
                table: "semester",
                column: "semester_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_specialization_major_id",
                table: "specialization",
                column: "major_id");

            migrationBuilder.CreateIndex(
                name: "IX_specialization_major_id_specialization_code",
                table: "specialization",
                columns: new[] { "major_id", "specialization_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_student_profile_curriculum_id",
                table: "student_profile",
                column: "curriculum_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_profile_major_id",
                table: "student_profile",
                column: "major_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_profile_specialization_id",
                table: "student_profile",
                column: "specialization_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_profile_user_id",
                table: "student_profile",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_student_profile_user_id_user_role",
                table: "student_profile",
                columns: new[] { "user_id", "user_role" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_subject_department_id",
                table: "subject",
                column: "department_id");

            migrationBuilder.CreateIndex(
                name: "IX_subject_subject_code",
                table: "subject",
                column: "subject_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_syllabus_created_by_author_role",
                table: "syllabus",
                columns: new[] { "created_by", "author_role" });

            migrationBuilder.CreateIndex(
                name: "IX_syllabus_subject_id",
                table: "syllabus",
                column: "subject_id");

            migrationBuilder.CreateIndex(
                name: "IX_syllabus_syllabus_code",
                table: "syllabus",
                column: "syllabus_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_topic_subject_id",
                table: "topic",
                column: "subject_id");

            migrationBuilder.CreateIndex(
                name: "IX_topic_subject_id_topic_code",
                table: "topic",
                columns: new[] { "subject_id", "topic_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_topic_syllabus_id",
                table: "topic",
                column: "syllabus_id");

            migrationBuilder.AddForeignKey(
                name: "FK_RefreshTokens_app_user_UserId",
                table: "RefreshTokens",
                column: "UserId",
                principalTable: "app_user",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RefreshTokens_app_user_UserId",
                table: "RefreshTokens");

            migrationBuilder.DropTable(
                name: "course_section");

            migrationBuilder.DropTable(
                name: "learning_material");

            migrationBuilder.DropTable(
                name: "lecturer_profile");

            migrationBuilder.DropTable(
                name: "question_option");

            migrationBuilder.DropTable(
                name: "student_profile");

            migrationBuilder.DropTable(
                name: "semester");

            migrationBuilder.DropTable(
                name: "question");

            migrationBuilder.DropTable(
                name: "curriculum");

            migrationBuilder.DropTable(
                name: "specialization");

            migrationBuilder.DropTable(
                name: "topic");

            migrationBuilder.DropTable(
                name: "major");

            migrationBuilder.DropTable(
                name: "syllabus");

            migrationBuilder.DropTable(
                name: "app_user");

            migrationBuilder.DropTable(
                name: "subject");

            migrationBuilder.DropTable(
                name: "department");

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    User_ID = table.Column<Guid>(type: "uuid", nullable: false),
                    Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Created_At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DOB = table.Column<DateOnly>(type: "date", nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Full_Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Gender = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Hash_Password = table.Column<string>(type: "text", nullable: false),
                    Phone_Number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Student"),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Updated_At = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Student_Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    User_Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.User_ID);
                });

            migrationBuilder.InsertData(
                table: "Users",
                columns: new[] { "User_ID", "Address", "Created_At", "DOB", "Email", "Full_Name", "Gender", "Hash_Password", "Phone_Number", "Role", "Status", "Updated_At", "Student_Code", "User_Name" },
                values: new object[,]
                {
                    { new Guid("11111111-0000-0000-0000-000000000001"), "LearnAble HQ", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1990, 1, 1), "admin@learnable.edu.vn", "Admin System", "Other", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000001", "Admin", "Active", null, null, "admin" },
                    { new Guid("22222222-0000-0000-0000-000000000001"), "Ho Chi Minh City", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1985, 3, 12), "lecturer1@learnable.edu.vn", "Lecturer One", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000011", "Lecturer", "Active", null, null, "lecturer1" },
                    { new Guid("22222222-0000-0000-0000-000000000002"), "Ha Noi", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1988, 7, 20), "lecturer2@learnable.edu.vn", "Lecturer Two", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000012", "Lecturer", "Active", null, null, "lecturer2" },
                    { new Guid("22222222-0000-0000-0000-000000000003"), "Da Nang", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1982, 11, 5), "lecturer3@learnable.edu.vn", "Lecturer Three", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000013", "Lecturer", "Active", null, null, "lecturer3" },
                    { new Guid("33333333-0000-0000-0000-000000000001"), "Binh Duong", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 2, 1), "student1@learnable.edu.vn", "Dinh Van Noi", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000101", "Student", "Active", null, "SE1234", "student1" },
                    { new Guid("33333333-0000-0000-0000-000000000002"), "Binh Duong", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 4, 3), "student2@learnable.edu.vn", "Tran Quoc Toan", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000102", "Student", "Active", null, "SE1224", "student2" },
                    { new Guid("33333333-0000-0000-0000-000000000003"), "Ho Chi Minh City", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2002, 6, 15), "student3@learnable.edu.vn", "Pasan Nguyen", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000103", "Student", "Active", null, "SE1237", "student3" },
                    { new Guid("33333333-0000-0000-0000-000000000004"), "Ho Chi Minh City", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 9, 22), "student4@learnable.edu.vn", "Ronal Do", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000104", "Student", "Active", null, "SE1245", "student4" },
                    { new Guid("33333333-0000-0000-0000-000000000005"), "Ha Noi", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2004, 1, 30), "student5@learnable.edu.vn", "Ankara Messi", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000105", "Student", "Active", null, "SE1285", "student5" },
                    { new Guid("33333333-0000-0000-0000-000000000006"), "Ha Noi", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2002, 12, 8), "student6@learnable.edu.vn", "Nguyen Van Muoi", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000106", "Student", "Active", null, "SE1184", "student6" },
                    { new Guid("33333333-0000-0000-0000-000000000007"), "Da Nang", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 5, 17), "student7@learnable.edu.vn", "Great Alexander", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000107", "Student", "Active", null, "SE1214", "student7" },
                    { new Guid("33333333-0000-0000-0000-000000000008"), "Can Tho", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2004, 3, 25), "student8@learnable.edu.vn", "Nguyen Phuong Hang", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000108", "Student", "Active", null, "SE1431", "student8" },
                    { new Guid("33333333-0000-0000-0000-000000000009"), "Can Tho", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 8, 11), "student9@learnable.edu.vn", "Donal Trump", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000109", "Student", "Active", null, "SE1291", "student9" },
                    { new Guid("33333333-0000-0000-0000-000000000010"), "Binh Duong", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2002, 10, 2), "student10@learnable.edu.vn", "Student Ten", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000110", "Student", "Active", null, "SE1223", "student10" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Student_Code",
                table: "Users",
                column: "Student_Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_User_Name",
                table: "Users",
                column: "User_Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_RefreshTokens_Users_UserId",
                table: "RefreshTokens",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "User_ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
