using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class InitialPostgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    User_ID = table.Column<Guid>(type: "uuid", nullable: false),
                    Full_Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DOB = table.Column<DateOnly>(type: "date", nullable: false),
                    Gender = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Phone_Number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Student_Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    User_Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Hash_Password = table.Column<string>(type: "text", nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Student"),
                    Created_At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Updated_At = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.User_ID);
                });

            migrationBuilder.CreateTable(
                name: "RefreshTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Token = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRevoked = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshTokens_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "User_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Users",
                columns: new[] { "User_ID", "Address", "Created_At", "DOB", "Email", "Full_Name", "Gender", "Hash_Password", "Phone_Number", "Role", "Status", "Updated_At", "Student_Code", "User_Name" },
                values: new object[,]
                {
                    { new Guid("11111111-0000-0000-0000-000000000001"), "LearnAble HQ", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1990, 1, 1), "admin@learnable.edu.vn", "Admin System", "Other", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000001", "Admin", "Active", null, null, "admin" },
                    { new Guid("22222222-0000-0000-0000-000000000001"), "Ho Chi Minh City", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1985, 3, 12), "lecturer1@learnable.edu.vn", "Lecturer One", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000011", "Lecturer", "Active", null, null, "lecturer1" },
                    { new Guid("22222222-0000-0000-0000-000000000002"), "Ha Noi", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1988, 7, 20), "lecturer2@learnable.edu.vn", "Lecturer Two", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000012", "Lecturer", "Active", null, null, "lecturer2" },
                    { new Guid("22222222-0000-0000-0000-000000000003"), "Da Nang", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1982, 11, 5), "lecturer3@learnable.edu.vn", "Lecturer Three", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000013", "Lecturer", "Active", null, null, "lecturer3" }
                });

            migrationBuilder.InsertData(
                table: "Users",
                columns: new[] { "User_ID", "Address", "Created_At", "DOB", "Email", "Full_Name", "Gender", "Hash_Password", "Phone_Number", "Status", "Updated_At", "Student_Code", "User_Name" },
                values: new object[,]
                {
                    { new Guid("33333333-0000-0000-0000-000000000001"), "Binh Duong", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 2, 1), "student1@learnable.edu.vn", "Dinh Van Noi", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000101", "Active", null, "SE1234", "student1" },
                    { new Guid("33333333-0000-0000-0000-000000000002"), "Binh Duong", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 4, 3), "student2@learnable.edu.vn", "Tran Quoc Toan", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000102", "Active", null, "SE1224", "student2" },
                    { new Guid("33333333-0000-0000-0000-000000000003"), "Ho Chi Minh City", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2002, 6, 15), "student3@learnable.edu.vn", "Pasan Nguyen", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000103", "Active", null, "SE1237", "student3" },
                    { new Guid("33333333-0000-0000-0000-000000000004"), "Ho Chi Minh City", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 9, 22), "student4@learnable.edu.vn", "Ronal Do", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000104", "Active", null, "SE1245", "student4" },
                    { new Guid("33333333-0000-0000-0000-000000000005"), "Ha Noi", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2004, 1, 30), "student5@learnable.edu.vn", "Ankara Messi", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000105", "Active", null, "SE1285", "student5" },
                    { new Guid("33333333-0000-0000-0000-000000000006"), "Ha Noi", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2002, 12, 8), "student6@learnable.edu.vn", "Nguyen Van Muoi", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000106", "Active", null, "SE1184", "student6" },
                    { new Guid("33333333-0000-0000-0000-000000000007"), "Da Nang", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 5, 17), "student7@learnable.edu.vn", "Great Alexander", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000107", "Active", null, "SE1214", "student7" },
                    { new Guid("33333333-0000-0000-0000-000000000008"), "Can Tho", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2004, 3, 25), "student8@learnable.edu.vn", "Nguyen Phuong Hang", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000108", "Active", null, "SE1431", "student8" },
                    { new Guid("33333333-0000-0000-0000-000000000009"), "Can Tho", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 8, 11), "student9@learnable.edu.vn", "Donal Trump", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000109", "Active", null, "SE1291", "student9" },
                    { new Guid("33333333-0000-0000-0000-000000000010"), "Binh Duong", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2002, 10, 2), "student10@learnable.edu.vn", "Student Ten", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000110", "Active", null, "SE1223", "student10" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_Token",
                table: "RefreshTokens",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId",
                table: "RefreshTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Student_Code",
                table: "Users",
                column: "Student_Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_User_Name",
                table: "Users",
                column: "User_Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RefreshTokens");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
