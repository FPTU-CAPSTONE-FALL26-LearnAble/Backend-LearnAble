using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddExamAttemptMonitoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "exam_attempt_monitoring_states",
                columns: table => new
                {
                    AttemptId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CameraStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_attempt_monitoring_states", x => x.AttemptId);
                    table.CheckConstraint("ck_monitoring_camera", "\"CameraStatus\" IN ('Recording','PermissionDenied','DeviceUnavailable','Stopped','Unknown')");
                    table.CheckConstraint("ck_monitoring_sequence", "\"SequenceNumber\" > 0");
                    table.ForeignKey(
                        name: "FK_exam_attempt_monitoring_states_exam_attempt_AttemptId",
                        column: x => x.AttemptId,
                        principalTable: "exam_attempt",
                        principalColumn: "attempt_id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exam_attempt_monitoring_states");
        }
    }
}
