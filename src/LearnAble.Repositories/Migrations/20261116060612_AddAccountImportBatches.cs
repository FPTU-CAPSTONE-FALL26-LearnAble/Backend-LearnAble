using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountImportBatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Fail safely on historical collisions; never merge or delete existing accounts.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT lower(btrim(email)) FROM app_user GROUP BY lower(btrim(email)) HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'Resolve existing case-insensitive email collisions before applying the account import migration.';
                    END IF;
                END $$;
                CREATE UNIQUE INDEX ux_app_user_email_ci ON app_user (lower(btrim(email)));
                """);
            migrationBuilder.CreateTable(
                name: "account_import_batch",
                columns: table => new
                {
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_security_version = table.Column<long>(type: "bigint", nullable: false),
                    role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    revision = table.Column<Guid>(type: "uuid", nullable: false),
                    source_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    encrypted_rows = table.Column<string>(type: "text", nullable: true),
                    total_rows = table.Column<int>(type: "integer", nullable: false),
                    error_rows = table.Column<int>(type: "integer", nullable: false),
                    failure_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lease_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lease_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    committed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    credentials_ciphertext = table.Column<string>(type: "text", nullable: true),
                    credentials_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    credentials_consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_account_import_batch", x => x.batch_id);
                    table.CheckConstraint("ck_account_import_counts", "total_rows > 0 AND error_rows >= 0 AND error_rows <= total_rows");
                    table.CheckConstraint("ck_account_import_expiry", "expires_at > created_at");
                    table.CheckConstraint("ck_account_import_lease", "status <> 'Processing' OR (lease_id IS NOT NULL AND lease_until IS NOT NULL)");
                    table.CheckConstraint("ck_account_import_role", "role IN ('Student','Lecturer','Examiner')");
                    table.CheckConstraint("ck_account_import_status", "status IN ('Preview','Invalid','Queued','Processing','Committed','Rejected','Expired')");
                    table.ForeignKey(
                        name: "FK_account_import_batch_app_user_created_by",
                        column: x => x.created_by,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_account_import_batch_university_university_id",
                        column: x => x.university_id,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "account_import_row",
                columns: table => new
                {
                    row_id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    row_number = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    errors_json = table.Column<string>(type: "text", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_account_import_row", x => x.row_id);
                    table.ForeignKey(
                        name: "FK_account_import_row_account_import_batch_batch_id",
                        column: x => x.batch_id,
                        principalTable: "account_import_batch",
                        principalColumn: "batch_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_account_import_row_app_user_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_account_import_batch_created_by_operation_id",
                table: "account_import_batch",
                columns: new[] { "created_by", "operation_id" },
                unique: true,
                filter: "operation_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_account_import_batch_expires_at",
                table: "account_import_batch",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_account_import_batch_status_lease_until_created_at",
                table: "account_import_batch",
                columns: new[] { "status", "lease_until", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_account_import_batch_university_id",
                table: "account_import_batch",
                column: "university_id");

            migrationBuilder.CreateIndex(
                name: "IX_account_import_row_batch_id_row_number",
                table: "account_import_row",
                columns: new[] { "batch_id", "row_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_account_import_row_user_id",
                table: "account_import_row",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX ux_app_user_email_ci;");
            migrationBuilder.DropTable(
                name: "account_import_row");

            migrationBuilder.DropTable(
                name: "account_import_batch");
        }
    }
}
