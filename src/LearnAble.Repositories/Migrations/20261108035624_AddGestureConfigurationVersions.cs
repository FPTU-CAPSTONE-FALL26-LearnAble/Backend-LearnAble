using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddGestureConfigurationVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "gesture_setting",
                columns: table => new
                {
                    setting_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    preferred_hand = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    confidence_threshold = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: false),
                    hold_duration_ms = table.Column<int>(type: "integer", nullable: false),
                    cooldown_ms = table.Column<int>(type: "integer", nullable: false),
                    require_release = table.Column<bool>(type: "boolean", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gesture_setting", x => x.setting_id);
                    table.CheckConstraint("ck_gesture_parameters", "preferred_hand IN ('Left','Right','Either') AND confidence_threshold BETWEEN 0 AND 1 AND hold_duration_ms BETWEEN 0 AND 10000 AND cooldown_ms BETWEEN 0 AND 60000");
                    table.CheckConstraint("ck_gesture_version", "version > 0 AND (updated_by IS NOT NULL OR version = 1)");
                    table.ForeignKey(
                        name: "FK_gesture_setting_app_user_updated_by",
                        column: x => x.updated_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "gesture_binding",
                columns: table => new
                {
                    binding_id = table.Column<Guid>(type: "uuid", nullable: false),
                    setting_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gesture_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    action_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gesture_binding", x => x.binding_id);
                    table.CheckConstraint("ck_gesture_binding_codes", "length(gesture_code) > 0 AND length(action_code) > 0 AND gesture_code = upper(gesture_code) AND action_code = upper(action_code)");
                    table.ForeignKey(
                        name: "FK_gesture_binding_app_user_updated_by",
                        column: x => x.updated_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_gesture_binding_gesture_setting_setting_id",
                        column: x => x.setting_id,
                        principalTable: "gesture_setting",
                        principalColumn: "setting_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "gesture_setting",
                columns: new[] { "setting_id", "confidence_threshold", "cooldown_ms", "hold_duration_ms", "is_enabled", "preferred_hand", "require_release", "updated_at", "updated_by", "version" },
                values: new object[] { new Guid("9a000000-0000-0000-0000-000000000001"), 0.85m, 1000, 500, false, "Either", true, new DateTimeOffset(new DateTime(2026, 11, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 1L });

            migrationBuilder.CreateIndex(
                name: "IX_gesture_binding_setting_id_gesture_code",
                table: "gesture_binding",
                columns: new[] { "setting_id", "gesture_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_gesture_binding_updated_by",
                table: "gesture_binding",
                column: "updated_by");

            migrationBuilder.CreateIndex(
                name: "IX_gesture_setting_updated_by",
                table: "gesture_setting",
                column: "updated_by");

            migrationBuilder.CreateIndex(
                name: "IX_gesture_setting_version",
                table: "gesture_setting",
                column: "version",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "gesture_binding");

            migrationBuilder.DropTable(
                name: "gesture_setting");
        }
    }
}
