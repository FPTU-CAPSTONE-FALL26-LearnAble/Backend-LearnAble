using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddWebFaceSignIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Purpose",
                table: "face_sign_in_tickets",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "Exam");

            migrationBuilder.AddColumn<string>(
                name: "LivenessModelVersion",
                table: "face_sign_in_attempts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "LivenessScore",
                table: "face_sign_in_attempts",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Purpose",
                table: "face_sign_in_attempts",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "Exam");

            migrationBuilder.AddCheckConstraint(
                name: "ck_face_ticket_purpose",
                table: "face_sign_in_tickets",
                sql: "\"Purpose\" IN ('Exam', 'Web')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_face_attempt_purpose",
                table: "face_sign_in_attempts",
                sql: "\"Purpose\" IN ('Exam', 'Web')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_face_ticket_purpose",
                table: "face_sign_in_tickets");

            migrationBuilder.DropCheckConstraint(
                name: "ck_face_attempt_purpose",
                table: "face_sign_in_attempts");

            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "face_sign_in_tickets");

            migrationBuilder.DropColumn(
                name: "LivenessModelVersion",
                table: "face_sign_in_attempts");

            migrationBuilder.DropColumn(
                name: "LivenessScore",
                table: "face_sign_in_attempts");

            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "face_sign_in_attempts");
        }
    }
}
