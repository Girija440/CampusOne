using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusOne.Migrations
{
    /// <inheritdoc />
    public partial class AddIndianSchoolStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Subjects_AcademicClassId",
                table: "Subjects");

            migrationBuilder.DropIndex(
                name: "IX_Sections_AcademicClassId",
                table: "Sections");

            migrationBuilder.AddColumn<int>(
                name: "AcademicGroupId",
                table: "Timetables",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PeriodNumber",
                table: "Timetables",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDemoData",
                table: "Teachers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AcademicGroupId",
                table: "TeacherAssignments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Subjects",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDemoData",
                table: "Subjects",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AcademicGroupId",
                table: "Students",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDemoData",
                table: "Students",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AcademicGroupId",
                table: "Sections",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClassTeacherId",
                table: "Sections",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Sections",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDemoData",
                table: "Sections",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Parents",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDemoData",
                table: "Parents",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AcademicGroupId",
                table: "Exams",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SectionId",
                table: "Exams",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DisplayOrder",
                table: "AcademicClasses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "AcademicClasses",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDemoData",
                table: "AcademicClasses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsHigherSecondary",
                table: "AcademicClasses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AcademicGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    AcademicYearId = table.Column<int>(type: "int", nullable: false),
                    AcademicClassId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDemoData = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcademicGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AcademicGroups_AcademicClasses_AcademicClassId",
                        column: x => x.AcademicClassId,
                        principalTable: "AcademicClasses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AcademicGroups_AcademicYears_AcademicYearId",
                        column: x => x.AcademicYearId,
                        principalTable: "AcademicYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AcademicGroupSubjects",
                columns: table => new
                {
                    AcademicGroupId = table.Column<int>(type: "int", nullable: false),
                    SubjectId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcademicGroupSubjects", x => new { x.AcademicGroupId, x.SubjectId });
                    table.ForeignKey(
                        name: "FK_AcademicGroupSubjects_AcademicGroups_AcademicGroupId",
                        column: x => x.AcademicGroupId,
                        principalTable: "AcademicGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AcademicGroupSubjects_Subjects_SubjectId",
                        column: x => x.SubjectId,
                        principalTable: "Subjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Timetables_AcademicGroupId",
                table: "Timetables",
                column: "AcademicGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherAssignments_AcademicGroupId",
                table: "TeacherAssignments",
                column: "AcademicGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Subjects_AcademicClassId_Name",
                table: "Subjects",
                columns: new[] { "AcademicClassId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Students_AcademicGroupId",
                table: "Students",
                column: "AcademicGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Sections_AcademicClassId_AcademicGroupId_Name",
                table: "Sections",
                columns: new[] { "AcademicClassId", "AcademicGroupId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sections_AcademicGroupId",
                table: "Sections",
                column: "AcademicGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Sections_ClassTeacherId",
                table: "Sections",
                column: "ClassTeacherId");

            migrationBuilder.CreateIndex(
                name: "IX_Exams_AcademicGroupId",
                table: "Exams",
                column: "AcademicGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Exams_SectionId",
                table: "Exams",
                column: "SectionId");

            migrationBuilder.CreateIndex(
                name: "IX_AcademicGroups_AcademicClassId",
                table: "AcademicGroups",
                column: "AcademicClassId");

            migrationBuilder.CreateIndex(
                name: "IX_AcademicGroups_AcademicYearId",
                table: "AcademicGroups",
                column: "AcademicYearId");

            migrationBuilder.CreateIndex(
                name: "IX_AcademicGroupSubjects_SubjectId",
                table: "AcademicGroupSubjects",
                column: "SubjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_Exams_AcademicGroups_AcademicGroupId",
                table: "Exams",
                column: "AcademicGroupId",
                principalTable: "AcademicGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Exams_Sections_SectionId",
                table: "Exams",
                column: "SectionId",
                principalTable: "Sections",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Sections_AcademicGroups_AcademicGroupId",
                table: "Sections",
                column: "AcademicGroupId",
                principalTable: "AcademicGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Sections_Teachers_ClassTeacherId",
                table: "Sections",
                column: "ClassTeacherId",
                principalTable: "Teachers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Students_AcademicGroups_AcademicGroupId",
                table: "Students",
                column: "AcademicGroupId",
                principalTable: "AcademicGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TeacherAssignments_AcademicGroups_AcademicGroupId",
                table: "TeacherAssignments",
                column: "AcademicGroupId",
                principalTable: "AcademicGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Timetables_AcademicGroups_AcademicGroupId",
                table: "Timetables",
                column: "AcademicGroupId",
                principalTable: "AcademicGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Exams_AcademicGroups_AcademicGroupId",
                table: "Exams");

            migrationBuilder.DropForeignKey(
                name: "FK_Exams_Sections_SectionId",
                table: "Exams");

            migrationBuilder.DropForeignKey(
                name: "FK_Sections_AcademicGroups_AcademicGroupId",
                table: "Sections");

            migrationBuilder.DropForeignKey(
                name: "FK_Sections_Teachers_ClassTeacherId",
                table: "Sections");

            migrationBuilder.DropForeignKey(
                name: "FK_Students_AcademicGroups_AcademicGroupId",
                table: "Students");

            migrationBuilder.DropForeignKey(
                name: "FK_TeacherAssignments_AcademicGroups_AcademicGroupId",
                table: "TeacherAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_Timetables_AcademicGroups_AcademicGroupId",
                table: "Timetables");

            migrationBuilder.DropTable(
                name: "AcademicGroupSubjects");

            migrationBuilder.DropTable(
                name: "AcademicGroups");

            migrationBuilder.DropIndex(
                name: "IX_Timetables_AcademicGroupId",
                table: "Timetables");

            migrationBuilder.DropIndex(
                name: "IX_TeacherAssignments_AcademicGroupId",
                table: "TeacherAssignments");

            migrationBuilder.DropIndex(
                name: "IX_Subjects_AcademicClassId_Name",
                table: "Subjects");

            migrationBuilder.DropIndex(
                name: "IX_Students_AcademicGroupId",
                table: "Students");

            migrationBuilder.DropIndex(
                name: "IX_Sections_AcademicClassId_AcademicGroupId_Name",
                table: "Sections");

            migrationBuilder.DropIndex(
                name: "IX_Sections_AcademicGroupId",
                table: "Sections");

            migrationBuilder.DropIndex(
                name: "IX_Sections_ClassTeacherId",
                table: "Sections");

            migrationBuilder.DropIndex(
                name: "IX_Exams_AcademicGroupId",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_Exams_SectionId",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "AcademicGroupId",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "PeriodNumber",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "IsDemoData",
                table: "Teachers");

            migrationBuilder.DropColumn(
                name: "AcademicGroupId",
                table: "TeacherAssignments");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Subjects");

            migrationBuilder.DropColumn(
                name: "IsDemoData",
                table: "Subjects");

            migrationBuilder.DropColumn(
                name: "AcademicGroupId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "IsDemoData",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "AcademicGroupId",
                table: "Sections");

            migrationBuilder.DropColumn(
                name: "ClassTeacherId",
                table: "Sections");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Sections");

            migrationBuilder.DropColumn(
                name: "IsDemoData",
                table: "Sections");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Parents");

            migrationBuilder.DropColumn(
                name: "IsDemoData",
                table: "Parents");

            migrationBuilder.DropColumn(
                name: "AcademicGroupId",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "SectionId",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "DisplayOrder",
                table: "AcademicClasses");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "AcademicClasses");

            migrationBuilder.DropColumn(
                name: "IsDemoData",
                table: "AcademicClasses");

            migrationBuilder.DropColumn(
                name: "IsHigherSecondary",
                table: "AcademicClasses");

            migrationBuilder.CreateIndex(
                name: "IX_Subjects_AcademicClassId",
                table: "Subjects",
                column: "AcademicClassId");

            migrationBuilder.CreateIndex(
                name: "IX_Sections_AcademicClassId",
                table: "Sections",
                column: "AcademicClassId");
        }
    }
}
