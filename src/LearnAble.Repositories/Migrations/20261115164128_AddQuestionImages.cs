using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddQuestionImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "image_revision",
                table: "question",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "question_image",
                columns: table => new
                {
                    image_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bucket = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    object_key = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    content_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    content_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_question_image", x => x.image_id);
                    table.CheckConstraint("ck_question_image_description", "length(trim(description)) BETWEEN 1 AND 2000 AND display_order > 0");
                    table.CheckConstraint("ck_question_image_dimensions", "width > 0 AND height > 0 AND width <= 8192 AND height <= 8192 AND width::bigint * height <= 20000000");
                    table.CheckConstraint("ck_question_image_file", "content_type IN ('image/jpeg','image/png','image/webp') AND size_bytes > 0 AND size_bytes <= 5242880 AND content_sha256 ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "FK_question_image_question_question_id",
                        column: x => x.question_id,
                        principalTable: "question",
                        principalColumn: "question_id",
                        onDelete: ReferentialAction.Restrict);
                });































            migrationBuilder.CreateIndex(
                name: "IX_question_image_bucket_object_key",
                table: "question_image",
                columns: new[] { "bucket", "object_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_question_image_question_id_display_order",
                table: "question_image",
                columns: new[] { "question_id", "display_order" },
                unique: true);
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_question_image() RETURNS trigger AS $$
                BEGIN
                    IF TG_OP = 'INSERT' THEN
                        PERFORM 1 FROM question WHERE question_id = NEW.question_id FOR UPDATE;
                        IF (SELECT count(*) FROM question_image WHERE question_id = NEW.question_id) >= 5 THEN
                            RAISE EXCEPTION 'A question supports at most five images' USING ERRCODE = '23514';
                        END IF;
                    ELSE
                        IF ROW(NEW.image_id, NEW.question_id, NEW.bucket, NEW.object_key, NEW.original_file_name,
                               NEW.content_type, NEW.size_bytes, NEW.content_sha256, NEW.width, NEW.height, NEW.created_at)
                           IS DISTINCT FROM
                           ROW(OLD.image_id, OLD.question_id, OLD.bucket, OLD.object_key, OLD.original_file_name,
                               OLD.content_type, OLD.size_bytes, OLD.content_sha256, OLD.width, OLD.height, OLD.created_at) THEN
                            RAISE EXCEPTION 'Question image identity and file metadata are immutable' USING ERRCODE = '23514';
                        END IF;
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER tr_guard_question_image BEFORE INSERT OR UPDATE ON question_image
                    FOR EACH ROW EXECUTE FUNCTION guard_question_image();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tr_guard_question_image ON question_image;
                DROP FUNCTION guard_question_image();
                """);
            migrationBuilder.DropTable(
                name: "question_image");

            migrationBuilder.DropColumn(
                name: "image_revision",
                table: "question");
        }
    }
}
