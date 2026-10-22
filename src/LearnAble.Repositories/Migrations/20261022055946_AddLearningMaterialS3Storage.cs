using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddLearningMaterialS3Storage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "bucket",
                table: "learning_material",
                type: "character varying(63)",
                maxLength: 63,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "file_sha256",
                table: "learning_material",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "object_key",
                table: "learning_material",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "revision",
                table: "learning_material",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "text_sha256",
                table: "learning_material",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "university_id",
                table: "learning_material",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Backfill every existing row from its actual topic, including non-seed user data.
            // Keep legacy URLs and OCR/indexing fields intact; no remote downloads occur here.
            migrationBuilder.Sql("""
                UPDATE learning_material AS m
                SET university_id = s.university_id, revision = m.material_id
                FROM topic AS t JOIN subject AS s ON s.subject_id = t.subject_id
                WHERE m.topic_id = t.topic_id;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_learning_material_university_id_file_sha256",
                table: "learning_material",
                columns: new[] { "university_id", "file_sha256" },
                unique: true,
                filter: "file_sha256 IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_learning_material_university_id_text_sha256",
                table: "learning_material",
                columns: new[] { "university_id", "text_sha256" },
                unique: true,
                filter: "text_sha256 IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_learning_material_university_university_id",
                table: "learning_material",
                column: "university_id",
                principalTable: "university",
                principalColumn: "university_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_learning_material_university_university_id",
                table: "learning_material");

            migrationBuilder.DropIndex(
                name: "IX_learning_material_university_id_file_sha256",
                table: "learning_material");

            migrationBuilder.DropIndex(
                name: "IX_learning_material_university_id_text_sha256",
                table: "learning_material");

            migrationBuilder.DropColumn(
                name: "bucket",
                table: "learning_material");

            migrationBuilder.DropColumn(
                name: "file_sha256",
                table: "learning_material");

            migrationBuilder.DropColumn(
                name: "object_key",
                table: "learning_material");

            migrationBuilder.DropColumn(
                name: "revision",
                table: "learning_material");

            migrationBuilder.DropColumn(
                name: "text_sha256",
                table: "learning_material");

            migrationBuilder.DropColumn(
                name: "university_id",
                table: "learning_material");
        }
    }
}
