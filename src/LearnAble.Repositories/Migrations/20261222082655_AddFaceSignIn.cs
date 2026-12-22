using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddFaceSignIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "face_check",
                table: "user_photo",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "face_embeddings",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    UniversityId = table.Column<Guid>(type: "uuid", nullable: false),
                    PhotoRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    ConsentRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    ModelVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EncryptedVector = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_face_embeddings", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_face_embeddings_app_user_UserId",
                        column: x => x.UserId,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_face_embeddings_university_UniversityId",
                        column: x => x.UniversityId,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "face_sign_in_attempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UniversityId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ClientIp = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Outcome = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Reason = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ModelVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CandidateCount = table.Column<int>(type: "integer", nullable: false),
                    BestScore = table.Column<double>(type: "double precision", nullable: true),
                    SecondScore = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_face_sign_in_attempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_face_sign_in_attempts_app_user_UserId",
                        column: x => x.UserId,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_face_sign_in_attempts_university_UniversityId",
                        column: x => x.UniversityId,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "face_sign_in_consents",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    UniversityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    PolicyVersion = table.Column<int>(type: "integer", nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_face_sign_in_consents", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_face_sign_in_consents_app_user_UserId",
                        column: x => x.UserId,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_face_sign_in_consents_university_UniversityId",
                        column: x => x.UniversityId,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "face_sign_in_tickets",
                columns: table => new
                {
                    TicketHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    UniversityId = table.Column<Guid>(type: "uuid", nullable: false),
                    PhotoRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    ConsentRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    SecurityVersion = table.Column<long>(type: "bigint", nullable: false),
                    ModelVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_face_sign_in_tickets", x => x.TicketHash);
                    table.ForeignKey(
                        name: "FK_face_sign_in_tickets_app_user_UserId",
                        column: x => x.UserId,
                        principalTable: "app_user",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_face_sign_in_tickets_university_UniversityId",
                        column: x => x.UniversityId,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_face_embeddings_UniversityId",
                table: "face_embeddings",
                column: "UniversityId");

            migrationBuilder.CreateIndex(
                name: "IX_face_sign_in_attempts_CreatedAt",
                table: "face_sign_in_attempts",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_face_sign_in_attempts_UniversityId",
                table: "face_sign_in_attempts",
                column: "UniversityId");

            migrationBuilder.CreateIndex(
                name: "IX_face_sign_in_attempts_UserId",
                table: "face_sign_in_attempts",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_face_sign_in_consents_UniversityId",
                table: "face_sign_in_consents",
                column: "UniversityId");

            migrationBuilder.CreateIndex(
                name: "IX_face_sign_in_tickets_ExpiresAt",
                table: "face_sign_in_tickets",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_face_sign_in_tickets_UniversityId",
                table: "face_sign_in_tickets",
                column: "UniversityId");

            migrationBuilder.CreateIndex(
                name: "IX_face_sign_in_tickets_UserId",
                table: "face_sign_in_tickets",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "face_embeddings");

            migrationBuilder.DropTable(
                name: "face_sign_in_attempts");

            migrationBuilder.DropTable(
                name: "face_sign_in_consents");

            migrationBuilder.DropTable(
                name: "face_sign_in_tickets");

            migrationBuilder.DropColumn(
                name: "face_check",
                table: "user_photo");
        }
    }
}
