using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddInvigilationAvailability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "invigilation_registration_period",
                columns: table => new
                {
                    period_id = table.Column<Guid>(type: "uuid", nullable: false),
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    semester_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    exam_from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    exam_to_date = table.Column<DateOnly>(type: "date", nullable: false),
                    registration_opens_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    registration_closes_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invigilation_registration_period", x => x.period_id);
                    table.CheckConstraint("ck_invigilation_period_dates", "exam_from_date <= exam_to_date AND registration_opens_at < registration_closes_at");
                    table.CheckConstraint("ck_invigilation_period_status", "status IN ('Draft','Open','Closed','Cancelled')");
                    table.ForeignKey(
                        name: "FK_invigilation_registration_period_app_user_created_by",
                        column: x => x.created_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invigilation_registration_period_semester_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semester",
                        principalColumn: "semester_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invigilation_registration_period_university_university_id",
                        column: x => x.university_id,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invigilation_registration_slot",
                columns: table => new
                {
                    slot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    period_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invigilation_registration_slot", x => x.slot_id);
                    table.CheckConstraint("ck_invigilation_slot_times", "starts_at < ends_at");
                    table.ForeignKey(
                        name: "FK_invigilation_registration_slot_invigilation_registration_pe~",
                        column: x => x.period_id,
                        principalTable: "invigilation_registration_period",
                        principalColumn: "period_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lecturer_invigilation_availability",
                columns: table => new
                {
                    slot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lecturer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lecturer_invigilation_availability", x => new { x.slot_id, x.lecturer_id });
                    table.ForeignKey(
                        name: "FK_lecturer_invigilation_availability_invigilation_registratio~",
                        column: x => x.slot_id,
                        principalTable: "invigilation_registration_slot",
                        principalColumn: "slot_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lecturer_invigilation_availability_lecturer_profile_lecture~",
                        column: x => x.lecturer_id,
                        principalTable: "lecturer_profile",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_invigilation_registration_period_created_by",
                table: "invigilation_registration_period",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_invigilation_registration_period_semester_id",
                table: "invigilation_registration_period",
                column: "semester_id");

            migrationBuilder.CreateIndex(
                name: "IX_invigilation_registration_period_university_id_semester_id_~",
                table: "invigilation_registration_period",
                columns: new[] { "university_id", "semester_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_invigilation_registration_slot_period_id_starts_at_ends_at",
                table: "invigilation_registration_slot",
                columns: new[] { "period_id", "starts_at", "ends_at" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lecturer_invigilation_availability_lecturer_id",
                table: "lecturer_invigilation_availability",
                column: "lecturer_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lecturer_invigilation_availability");

            migrationBuilder.DropTable(
                name: "invigilation_registration_slot");

            migrationBuilder.DropTable(
                name: "invigilation_registration_period");
        }
    }
}
