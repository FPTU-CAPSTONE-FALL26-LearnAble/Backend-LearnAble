using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddResultReleaseMessaging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_type",
                table: "notification");

            migrationBuilder.CreateTable(
                name: "result_release_event",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    UniversityId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReleaseRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    ReleasedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ReleasedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_result_release_event", x => x.EventId);
                    table.ForeignKey(
                        name: "FK_result_release_event_app_user_ReleasedBy",
                        column: x => x.ReleasedBy,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_result_release_event_university_UniversityId",
                        column: x => x.UniversityId,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "result_release_delivery",
                columns: table => new
                {
                    DeliveryId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    LeaseId = table.Column<Guid>(type: "uuid", nullable: true),
                    LeaseUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AvailableAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ProviderMessageId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_result_release_delivery", x => x.DeliveryId);
                    table.ForeignKey(
                        name: "FK_result_release_delivery_app_user_StudentId",
                        column: x => x.StudentId,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_result_release_delivery_result_release_event_EventId",
                        column: x => x.EventId,
                        principalTable: "result_release_event",
                        principalColumn: "EventId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_type",
                table: "notification",
                sql: "notification_type IN ('GeneralAnnouncement','SystemMaintenance','ExamSchedulePublished','PracticeSubmissionNeedsGrading','ResultsReleased')");

            migrationBuilder.CreateIndex(
                name: "IX_result_release_delivery_EventId_StudentId_Channel",
                table: "result_release_delivery",
                columns: new[] { "EventId", "StudentId", "Channel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_result_release_delivery_Status_AvailableAt_PublishedAt",
                table: "result_release_delivery",
                columns: new[] { "Status", "AvailableAt", "PublishedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_result_release_delivery_StudentId",
                table: "result_release_delivery",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_result_release_event_ReleasedBy",
                table: "result_release_event",
                column: "ReleasedBy");

            migrationBuilder.CreateIndex(
                name: "IX_result_release_event_SourceType_SourceId_ReleaseRevision",
                table: "result_release_event",
                columns: new[] { "SourceType", "SourceId", "ReleaseRevision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_result_release_event_UniversityId",
                table: "result_release_event",
                column: "UniversityId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "result_release_delivery");

            migrationBuilder.DropTable(
                name: "result_release_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_type",
                table: "notification");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_type",
                table: "notification",
                sql: "notification_type IN ('GeneralAnnouncement','SystemMaintenance','ExamSchedulePublished','PracticeSubmissionNeedsGrading')");
        }
    }
}
