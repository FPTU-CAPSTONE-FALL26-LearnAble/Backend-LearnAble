using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class Adjust_User : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "User_Name",
                table: "Users",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AddColumn<string>(
                name: "Full_Name",
                table: "Users",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Student_Code",
                table: "Users",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("11111111-0000-0000-0000-000000000001"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Admin System", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", null, "admin" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("22222222-0000-0000-0000-000000000001"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Lecturer One", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", null, "lecturer1" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("22222222-0000-0000-0000-000000000002"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Lecturer Two", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", null, "lecturer2" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("22222222-0000-0000-0000-000000000003"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Lecturer Three", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", null, "lecturer3" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000001"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Dinh Van Noi", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "SE1234", "student1" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000002"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Tran Quoc Toan", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "SE1224", "student2" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000003"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Pasan Nguyen", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "SE1237", "student3" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000004"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Ronal Do", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "SE1245", "student4" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000005"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Ankara Messi", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "SE1285", "student5" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000006"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Nguyen Van Muoi", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "SE1184", "student6" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000007"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Great Alexander", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "SE1214", "student7" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000008"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Nguyen Phuong Hang", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "SE1431", "student8" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000009"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Donal Trump", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "SE1291", "student9" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000010"),
                columns: new[] { "Full_Name", "Hash_Password", "Student_Code", "User_Name" },
                values: new object[] { "Student Ten", "$2a$11$ncvzqT1trSKoYBp.uaifVO85Fq2EZTKud2c8S1LG6fg5H57Hpnh0W", "SE1223", "student10" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_Student_Code",
                table: "Users",
                column: "Student_Code",
                unique: true,
                filter: "[Student_Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_User_Name",
                table: "Users",
                column: "User_Name",
                unique: true,
                filter: "[User_Name] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_Student_Code",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_User_Name",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Full_Name",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Student_Code",
                table: "Users");

            migrationBuilder.AlterColumn<string>(
                name: "User_Name",
                table: "Users",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("11111111-0000-0000-0000-000000000001"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Admin System" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("22222222-0000-0000-0000-000000000001"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Lecturer One" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("22222222-0000-0000-0000-000000000002"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Lecturer Two" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("22222222-0000-0000-0000-000000000003"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Lecturer Three" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000001"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Dinh Van Noi" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000002"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Tran Quoc Toan" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000003"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Pasan Nguyen" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000004"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Ronal Do" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000005"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Ankara Messi" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000006"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Nguyen Van Muoi" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000007"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Great Alexander" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000008"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Nguyen Phuong Hang" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000009"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Donal Trump" });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "User_ID",
                keyValue: new Guid("33333333-0000-0000-0000-000000000010"),
                columns: new[] { "Hash_Password", "User_Name" },
                values: new object[] { "$2a$11$8K1p/a0dURXAm7QiTRqFO.3W6qDVptOnhRAgFdmVvj9uOfk1FfMU2", "Student Ten" });
        }
    }
}
