using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddSharedExamShifts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_exam_schedule_exam_shift_id",
                table: "exam_schedule");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "opened_at",
                table: "exam_shift",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "opened_by",
                table: "exam_shift",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "published_at",
                table: "exam_shift",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "shared_exam_subject_id",
                table: "exam_shift",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "exam_shift",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<Guid>(
                name: "room_id",
                table: "exam_schedule",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "paper_version_id",
                table: "exam_attempt",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "snapshot_scoring_policy",
                table: "exam_attempt",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "exam_shift_paper_selection",
                columns: table => new
                {
                    selection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paper_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    selected_by = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    selected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    released_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_shift_paper_selection", x => x.selection_id);
                    table.CheckConstraint("ck_consumed_selection_not_released", "consumed_at IS NULL OR released_at IS NULL");
                    table.ForeignKey(
                        name: "FK_exam_shift_paper_selection_exam_paper_version_paper_version~",
                        column: x => x.paper_version_id,
                        principalTable: "exam_paper_version",
                        principalColumn: "paper_version_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_shift_paper_selection_exam_shift_exam_shift_id",
                        column: x => x.exam_shift_id,
                        principalTable: "exam_shift",
                        principalColumn: "exam_shift_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_exam_shift_shared_exam_subject_id",
                table: "exam_shift",
                column: "shared_exam_subject_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_schedule_exam_shift_id",
                table: "exam_schedule",
                column: "exam_shift_id",
                unique: true,
                filter: "status <> 'Cancelled' AND room_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_exam_schedule_exam_shift_id_room_id",
                table: "exam_schedule",
                columns: new[] { "exam_shift_id", "room_id" },
                unique: true,
                filter: "room_id IS NOT NULL AND status <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_exam_schedule_room_id",
                table: "exam_schedule",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_attempt_paper_version_id",
                table: "exam_attempt",
                column: "paper_version_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_shift_paper_selection_exam_shift_id",
                table: "exam_shift_paper_selection",
                column: "exam_shift_id",
                unique: true,
                filter: "released_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_exam_shift_paper_selection_exam_shift_id_operation_id",
                table: "exam_shift_paper_selection",
                columns: new[] { "exam_shift_id", "operation_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_shift_paper_selection_paper_version_id",
                table: "exam_shift_paper_selection",
                column: "paper_version_id",
                unique: true,
                filter: "released_at IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_exam_attempt_exam_paper_version_paper_version_id",
                table: "exam_attempt",
                column: "paper_version_id",
                principalTable: "exam_paper_version",
                principalColumn: "paper_version_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_exam_schedule_exam_room_room_id",
                table: "exam_schedule",
                column: "room_id",
                principalTable: "exam_room",
                principalColumn: "exam_room_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_exam_shift_exam_subject_shared_exam_subject_id",
                table: "exam_shift",
                column: "shared_exam_subject_id",
                principalTable: "exam_subject",
                principalColumn: "exam_subject_id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql("UPDATE exam_schedule s SET room_id = e.exam_room_id FROM exam_shift e WHERE s.exam_shift_id = e.exam_shift_id AND s.room_id IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_exam_attempt_exam_paper_version_paper_version_id",
                table: "exam_attempt");

            migrationBuilder.DropForeignKey(
                name: "FK_exam_schedule_exam_room_room_id",
                table: "exam_schedule");

            migrationBuilder.DropForeignKey(
                name: "FK_exam_shift_exam_subject_shared_exam_subject_id",
                table: "exam_shift");

            migrationBuilder.DropTable(
                name: "exam_shift_paper_selection");

            migrationBuilder.DropIndex(
                name: "IX_exam_shift_shared_exam_subject_id",
                table: "exam_shift");

            migrationBuilder.DropIndex(
                name: "IX_exam_schedule_exam_shift_id",
                table: "exam_schedule");

            migrationBuilder.DropIndex(
                name: "IX_exam_schedule_exam_shift_id_room_id",
                table: "exam_schedule");

            migrationBuilder.DropIndex(
                name: "IX_exam_schedule_room_id",
                table: "exam_schedule");

            migrationBuilder.DropIndex(
                name: "IX_exam_attempt_paper_version_id",
                table: "exam_attempt");

            migrationBuilder.DropColumn(
                name: "opened_at",
                table: "exam_shift");

            migrationBuilder.DropColumn(
                name: "opened_by",
                table: "exam_shift");

            migrationBuilder.DropColumn(
                name: "published_at",
                table: "exam_shift");

            migrationBuilder.DropColumn(
                name: "shared_exam_subject_id",
                table: "exam_shift");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "exam_shift");

            migrationBuilder.DropColumn(
                name: "room_id",
                table: "exam_schedule");

            migrationBuilder.DropColumn(
                name: "paper_version_id",
                table: "exam_attempt");

            migrationBuilder.DropColumn(
                name: "snapshot_scoring_policy",
                table: "exam_attempt");

            migrationBuilder.CreateIndex(
                name: "IX_exam_schedule_exam_shift_id",
                table: "exam_schedule",
                column: "exam_shift_id",
                unique: true,
                filter: "status <> 'Cancelled'");
        }
    }
}
