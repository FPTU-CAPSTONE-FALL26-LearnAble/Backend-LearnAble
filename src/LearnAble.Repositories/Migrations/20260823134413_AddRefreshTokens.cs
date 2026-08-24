using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddRefreshTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RefreshTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Token = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsRevoked = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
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
                columns: new[] { "User_ID", "Address", "Created_At", "DOB", "Email", "Gender", "Hash_Password", "Phone_Number", "Role", "Status", "Updated_At", "User_Name" },
                values: new object[,]
                {
                    { new Guid("11111111-0000-0000-0000-000000000001"), "LearnAble HQ", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1990, 1, 1), "admin@learnable.edu.vn", "Other", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000001", "Admin", "Active", null, "Admin System" },
                    { new Guid("22222222-0000-0000-0000-000000000001"), "Ho Chi Minh City", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1985, 3, 12), "lecturer1@learnable.edu.vn", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000011", "Lecturer", "Active", null, "Lecturer One" },
                    { new Guid("22222222-0000-0000-0000-000000000002"), "Ha Noi", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1988, 7, 20), "lecturer2@learnable.edu.vn", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000012", "Lecturer", "Active", null, "Lecturer Two" },
                    { new Guid("22222222-0000-0000-0000-000000000003"), "Da Nang", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(1982, 11, 5), "lecturer3@learnable.edu.vn", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000013", "Lecturer", "Active", null, "Lecturer Three" }
                });

            migrationBuilder.InsertData(
                table: "Users",
                columns: new[] { "User_ID", "Address", "Created_At", "DOB", "Email", "Gender", "Hash_Password", "Phone_Number", "Status", "Updated_At", "User_Name" },
                values: new object[,]
                {
                    { new Guid("33333333-0000-0000-0000-000000000001"), "Binh Duong", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 2, 1), "student1@learnable.edu.vn", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000101", "Active", null, "Dinh Van Noi" },
                    { new Guid("33333333-0000-0000-0000-000000000002"), "Binh Duong", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 4, 3), "student2@learnable.edu.vn", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000102", "Active", null, "Tran Quoc Toan" },
                    { new Guid("33333333-0000-0000-0000-000000000003"), "Ho Chi Minh City", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2002, 6, 15), "student3@learnable.edu.vn", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000103", "Active", null, "Pasan Nguyen" },
                    { new Guid("33333333-0000-0000-0000-000000000004"), "Ho Chi Minh City", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 9, 22), "student4@learnable.edu.vn", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000104", "Active", null, "Ronal Do" },
                    { new Guid("33333333-0000-0000-0000-000000000005"), "Ha Noi", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2004, 1, 30), "student5@learnable.edu.vn", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000105", "Active", null, "Ankara Messi" },
                    { new Guid("33333333-0000-0000-0000-000000000006"), "Ha Noi", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2002, 12, 8), "student6@learnable.edu.vn", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000106", "Active", null, "Nguyen Van Muoi" },
                    { new Guid("33333333-0000-0000-0000-000000000007"), "Da Nang", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 5, 17), "student7@learnable.edu.vn", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000107", "Active", null, "Great Alexander" },
                    { new Guid("33333333-0000-0000-0000-000000000008"), "Can Tho", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2004, 3, 25), "student8@learnable.edu.vn", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000108", "Active", null, "Nguyen Phuong Hang" },
                    { new Guid("33333333-0000-0000-0000-000000000009"), "Can Tho", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2003, 8, 11), "student9@learnable.edu.vn", "Male", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000109", "Active", null, "Donal Trump" },
                    { new Guid("33333333-0000-0000-0000-000000000010"), "Binh Duong", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new DateOnly(2002, 10, 2), "student10@learnable.edu.vn", "Female", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "0900000110", "Active", null, "Student Ten" }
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RefreshTokens");

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("11111111-0000-0000-0000-000000000001"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("22222222-0000-0000-0000-000000000001"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("22222222-0000-0000-0000-000000000002"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("22222222-0000-0000-0000-000000000003"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000001"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000002"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000003"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000004"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000005"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000006"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000007"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000008"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000009"));

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000010"));
        }
    }
}
