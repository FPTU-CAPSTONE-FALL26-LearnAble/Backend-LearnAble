using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddCurriculumSubjectSuggestedSemester : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "suggested_semester",
                table: "curriculum_subject",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_curriculum_subject_semester",
                table: "curriculum_subject",
                sql: "suggested_semester > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_curriculum_subject_semester",
                table: "curriculum_subject");

            migrationBuilder.DropColumn(
                name: "suggested_semester",
                table: "curriculum_subject");
        }
    }
}
