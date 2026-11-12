using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddSealedExamPaperVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "requires_sealing",
                table: "exam_subject",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "exam_paper_version",
                columns: table => new
                {
                    paper_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_paper_id = table.Column<Guid>(type: "uuid", nullable: false),
                    university_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sealed_by = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    format_version = table.Column<int>(type: "integer", nullable: false),
                    storage_bucket = table.Column<string>(type: "text", nullable: false),
                    encrypted_object_key = table.Column<string>(type: "text", nullable: false),
                    storage_version_id = table.Column<string>(type: "text", nullable: false),
                    ciphertext_sha256 = table.Column<string>(type: "text", nullable: false),
                    key_id = table.Column<string>(type: "text", nullable: false),
                    wrapped_data_key = table.Column<byte[]>(type: "bytea", nullable: false),
                    question_count = table.Column<int>(type: "integer", nullable: false),
                    total_score = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    sealed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_to_pool_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_paper_version", x => x.paper_version_id);
                    table.ForeignKey(
                        name: "FK_exam_paper_version_exam_paper_exam_paper_id",
                        column: x => x.exam_paper_id,
                        principalTable: "exam_paper",
                        principalColumn: "exam_paper_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_paper_version_university_university_id",
                        column: x => x.university_id,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_exam_paper_version_exam_paper_id",
                table: "exam_paper_version",
                column: "exam_paper_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_paper_version_university_id_status",
                table: "exam_paper_version",
                columns: new[] { "university_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exam_paper_version");

            migrationBuilder.DropColumn(
                name: "requires_sealing",
                table: "exam_subject");
        }
    }
}
