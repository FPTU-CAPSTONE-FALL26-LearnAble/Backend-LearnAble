using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class LinkExamScheduleInvigilationSlot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "invigilation_slot_id",
                table: "exam_schedule",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_schedule_invigilation_slot_id",
                table: "exam_schedule",
                column: "invigilation_slot_id");

            migrationBuilder.AddForeignKey(
                name: "FK_exam_schedule_invigilation_registration_slot_invigilation_s~",
                table: "exam_schedule",
                column: "invigilation_slot_id",
                principalTable: "invigilation_registration_slot",
                principalColumn: "slot_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_exam_schedule_invigilation_registration_slot_invigilation_s~",
                table: "exam_schedule");

            migrationBuilder.DropIndex(
                name: "IX_exam_schedule_invigilation_slot_id",
                table: "exam_schedule");

            migrationBuilder.DropColumn(
                name: "invigilation_slot_id",
                table: "exam_schedule");
        }
    }
}
