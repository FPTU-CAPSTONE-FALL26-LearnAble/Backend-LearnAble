using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddUserShortcuts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_shortcut",
                columns: table => new
                {
                    shortcut_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    key_combination = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_shortcut", x => x.shortcut_id);
                    table.CheckConstraint("ck_user_shortcut_action", "action_code ~ '^[A-Z][A-Z0-9_]{0,63}$'");
                    table.CheckConstraint("ck_user_shortcut_key", "key_combination ~ '^(Ctrl[+])?(Alt[+])?(Shift[+])?(Meta[+])?(Key[A-Z]|Digit[0-9]|Arrow(Up|Down|Left|Right)|Home|End|PageUp|PageDown|Space|Enter|Escape)$' AND key_combination ~ '(^|[+])(Ctrl|Alt|Meta)[+]'");
                    table.CheckConstraint("ck_user_shortcut_timestamps", "updated_at >= created_at");
                    table.ForeignKey(
                        name: "FK_user_shortcut_app_user_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_user_shortcut_user_id_action_code",
                table: "user_shortcut",
                columns: new[] { "user_id", "action_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_shortcut_user_id_key_combination",
                table: "user_shortcut",
                columns: new[] { "user_id", "key_combination" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_shortcut");
        }
    }
}
