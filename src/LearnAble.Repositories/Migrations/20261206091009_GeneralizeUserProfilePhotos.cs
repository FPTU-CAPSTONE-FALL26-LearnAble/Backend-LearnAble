using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations;

public partial class GeneralizeUserProfilePhotos : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // StudentProfile.UserId already equals AppUser.UserId. Preserve every row
        // and its upload/S3 reference while changing the principal relationship.
        migrationBuilder.DropForeignKey("FK_student_photo_student_profile_student_id", "student_photo");
        migrationBuilder.RenameTable(name: "student_photo", newName: "user_photo");
        migrationBuilder.RenameColumn(name: "student_id", table: "user_photo", newName: "user_id");
        migrationBuilder.RenameIndex(name: "IX_student_photo_upload_id", table: "user_photo", newName: "IX_user_photo_upload_id");
        migrationBuilder.RenameIndex(name: "IX_student_photo_uploaded_by", table: "user_photo", newName: "IX_user_photo_uploaded_by");
        migrationBuilder.Sql("""
            ALTER TABLE user_photo RENAME CONSTRAINT "PK_student_photo" TO "PK_user_photo";
            ALTER TABLE user_photo RENAME CONSTRAINT "FK_student_photo_account_import_photo_upload_id" TO "FK_user_photo_account_import_photo_upload_id";
            ALTER TABLE user_photo RENAME CONSTRAINT "FK_student_photo_app_user_uploaded_by" TO "FK_user_photo_app_user_uploaded_by";
            """);
        migrationBuilder.AddForeignKey(name: "FK_user_photo_app_user_user_id", table: "user_photo",
            column: "user_id", principalTable: "app_user", principalColumn: "user_id", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Reverting cannot discard Lecturer/Examiner/Staff photos or link them to
        // a StudentProfile that does not exist. Abort the transaction instead.
        migrationBuilder.Sql("""
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM user_photo p WHERE NOT EXISTS
                    (SELECT 1 FROM student_profile s WHERE s.user_id = p.user_id)) THEN
                    RAISE EXCEPTION 'Cannot revert profile photos without a StudentProfile for every owner.';
                END IF;
            END; $$;
            """);
        migrationBuilder.DropForeignKey("FK_user_photo_app_user_user_id", "user_photo");
        migrationBuilder.RenameIndex(name: "IX_user_photo_upload_id", table: "user_photo", newName: "IX_student_photo_upload_id");
        migrationBuilder.RenameIndex(name: "IX_user_photo_uploaded_by", table: "user_photo", newName: "IX_student_photo_uploaded_by");
        migrationBuilder.Sql("""
            ALTER TABLE user_photo RENAME CONSTRAINT "PK_user_photo" TO "PK_student_photo";
            ALTER TABLE user_photo RENAME CONSTRAINT "FK_user_photo_account_import_photo_upload_id" TO "FK_student_photo_account_import_photo_upload_id";
            ALTER TABLE user_photo RENAME CONSTRAINT "FK_user_photo_app_user_uploaded_by" TO "FK_student_photo_app_user_uploaded_by";
            """);
        migrationBuilder.RenameColumn(name: "user_id", table: "user_photo", newName: "student_id");
        migrationBuilder.RenameTable(name: "user_photo", newName: "student_photo");
        migrationBuilder.AddForeignKey(name: "FK_student_photo_student_profile_student_id", table: "student_photo",
            column: "student_id", principalTable: "student_profile", principalColumn: "user_id", onDelete: ReferentialAction.Restrict);
    }
}
