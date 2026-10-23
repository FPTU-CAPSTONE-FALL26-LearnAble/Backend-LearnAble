using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddExamScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "exam_room",
                columns: table => new
                {
                    exam_room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    building = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    floor = table.Column<int>(type: "integer", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_room", x => x.exam_room_id);
                    table.ForeignKey(
                        name: "FK_exam_room_university_university_id",
                        column: x => x.university_id,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_shift",
                columns: table => new
                {
                    exam_shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_shift", x => x.exam_shift_id);
                    table.CheckConstraint("ck_exam_shift_time", "starts_at < ends_at");
                    table.ForeignKey(
                        name: "FK_exam_shift_exam_room_exam_room_id",
                        column: x => x.exam_room_id,
                        principalTable: "exam_room",
                        principalColumn: "exam_room_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "room_seat",
                columns: table => new
                {
                    seat_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seat_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    row_number = table.Column<int>(type: "integer", nullable: false),
                    column_number = table.Column<int>(type: "integer", nullable: false),
                    is_available = table.Column<bool>(type: "boolean", nullable: false),
                    has_computer = table.Column<bool>(type: "boolean", nullable: false),
                    has_camera = table.Column<bool>(type: "boolean", nullable: false),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_room_seat", x => x.seat_id);
                    table.CheckConstraint("ck_room_seat_position", "row_number > 0 AND column_number > 0");
                    table.ForeignKey(
                        name: "FK_room_seat_exam_room_exam_room_id",
                        column: x => x.exam_room_id,
                        principalTable: "exam_room",
                        principalColumn: "exam_room_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_schedule",
                columns: table => new
                {
                    exam_schedule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entry_opens_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    entry_closes_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    opened_by = table.Column<Guid>(type: "uuid", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_schedule", x => x.exam_schedule_id);
                    table.CheckConstraint("ck_exam_schedule_entry", "entry_opens_at < entry_closes_at");
                    table.ForeignKey(
                        name: "FK_exam_schedule_app_user_opened_by",
                        column: x => x.opened_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_schedule_exam_shift_exam_shift_id",
                        column: x => x.exam_shift_id,
                        principalTable: "exam_shift",
                        principalColumn: "exam_shift_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_schedule_exam_subject_exam_subject_id",
                        column: x => x.exam_subject_id,
                        principalTable: "exam_subject",
                        principalColumn: "exam_subject_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_enrollment",
                columns: table => new
                {
                    enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_schedule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    extra_time_minutes = table.Column<int>(type: "integer", nullable: false),
                    accommodation_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    recording_consent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    consent_policy_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    registered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_enrollment", x => x.enrollment_id);
                    table.CheckConstraint("ck_exam_enrollment_extra_time", "extra_time_minutes >= 0");
                    table.ForeignKey(
                        name: "FK_exam_enrollment_exam_schedule_exam_schedule_id",
                        column: x => x.exam_schedule_id,
                        principalTable: "exam_schedule",
                        principalColumn: "exam_schedule_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_enrollment_student_profile_student_id",
                        column: x => x.student_id,
                        principalTable: "student_profile",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invigilator_assignment",
                columns: table => new
                {
                    assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_schedule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lecturer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assignment_role = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invigilator_assignment", x => x.assignment_id);
                    table.ForeignKey(
                        name: "FK_invigilator_assignment_exam_schedule_exam_schedule_id",
                        column: x => x.exam_schedule_id,
                        principalTable: "exam_schedule",
                        principalColumn: "exam_schedule_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invigilator_assignment_lecturer_profile_lecturer_id",
                        column: x => x.lecturer_id,
                        principalTable: "lecturer_profile",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "student_exam_sheet",
                columns: table => new
                {
                    student_exam_sheet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seat_id = table.Column<Guid>(type: "uuid", nullable: false),
                    checked_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    checked_in_by = table.Column<Guid>(type: "uuid", nullable: true),
                    checked_out_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    checked_out_by = table.Column<Guid>(type: "uuid", nullable: true),
                    attendance_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_student_exam_sheet", x => x.student_exam_sheet_id);
                    table.ForeignKey(
                        name: "FK_student_exam_sheet_app_user_checked_in_by",
                        column: x => x.checked_in_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_exam_sheet_app_user_checked_out_by",
                        column: x => x.checked_out_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_exam_sheet_exam_enrollment_enrollment_id",
                        column: x => x.enrollment_id,
                        principalTable: "exam_enrollment",
                        principalColumn: "enrollment_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_exam_sheet_room_seat_seat_id",
                        column: x => x.seat_id,
                        principalTable: "room_seat",
                        principalColumn: "seat_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_exam_enrollment_exam_schedule_id_student_id",
                table: "exam_enrollment",
                columns: new[] { "exam_schedule_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_enrollment_student_id",
                table: "exam_enrollment",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_room_university_id_room_code",
                table: "exam_room",
                columns: new[] { "university_id", "room_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_schedule_exam_shift_id",
                table: "exam_schedule",
                column: "exam_shift_id",
                unique: true,
                filter: "status <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_exam_schedule_exam_subject_id",
                table: "exam_schedule",
                column: "exam_subject_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_schedule_opened_by",
                table: "exam_schedule",
                column: "opened_by");

            migrationBuilder.CreateIndex(
                name: "IX_exam_shift_exam_room_id_starts_at_ends_at",
                table: "exam_shift",
                columns: new[] { "exam_room_id", "starts_at", "ends_at" });

            migrationBuilder.CreateIndex(
                name: "IX_invigilator_assignment_exam_schedule_id",
                table: "invigilator_assignment",
                column: "exam_schedule_id",
                unique: true,
                filter: "status = 'Assigned' AND assignment_role = 'Chief'");

            migrationBuilder.CreateIndex(
                name: "IX_invigilator_assignment_exam_schedule_id_lecturer_id",
                table: "invigilator_assignment",
                columns: new[] { "exam_schedule_id", "lecturer_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_invigilator_assignment_lecturer_id",
                table: "invigilator_assignment",
                column: "lecturer_id");

            migrationBuilder.CreateIndex(
                name: "IX_room_seat_exam_room_id_row_number_column_number",
                table: "room_seat",
                columns: new[] { "exam_room_id", "row_number", "column_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_room_seat_exam_room_id_seat_code",
                table: "room_seat",
                columns: new[] { "exam_room_id", "seat_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_student_exam_sheet_checked_in_by",
                table: "student_exam_sheet",
                column: "checked_in_by");

            migrationBuilder.CreateIndex(
                name: "IX_student_exam_sheet_checked_out_by",
                table: "student_exam_sheet",
                column: "checked_out_by");

            migrationBuilder.CreateIndex(
                name: "IX_student_exam_sheet_enrollment_id",
                table: "student_exam_sheet",
                column: "enrollment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_student_exam_sheet_seat_id",
                table: "student_exam_sheet",
                column: "seat_id");

            // The ERD has no schedule_id on the sheet. Validate the relationship and
            // seat uniqueness through enrollment instead of adding denormalized fields.
            migrationBuilder.Sql("""
                CREATE FUNCTION validate_exam_sheet_assignment() RETURNS trigger AS $$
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
                CREATE TRIGGER tr_validate_exam_sheet_assignment
                    BEFORE INSERT OR UPDATE OF enrollment_id, seat_id ON student_exam_sheet
                    FOR EACH ROW EXECUTE FUNCTION validate_exam_sheet_assignment();
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER tr_validate_exam_sheet_assignment ON student_exam_sheet; DROP FUNCTION validate_exam_sheet_assignment();");
            migrationBuilder.DropTable(
                name: "invigilator_assignment");

            migrationBuilder.DropTable(
                name: "student_exam_sheet");

            migrationBuilder.DropTable(
                name: "exam_enrollment");

            migrationBuilder.DropTable(
                name: "room_seat");

            migrationBuilder.DropTable(
                name: "exam_schedule");

            migrationBuilder.DropTable(
                name: "exam_shift");

            migrationBuilder.DropTable(
                name: "exam_room");
        }
    }
}
