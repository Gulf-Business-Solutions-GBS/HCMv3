using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HCMv3.Migrations
{
    /// <inheritdoc />
    public partial class Dropped_EmployeeDisciplinary_DisciplinaryDeductionTypeId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeDisciplinaries_DisciplinaryDeductionTypes_DisciplinaryDeductionTypeId",
                table: "EmployeeDisciplinaries");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeDisciplinaries_DisciplinaryDeductionTypeId",
                table: "EmployeeDisciplinaries");

            migrationBuilder.DropColumn(
                name: "DisciplinaryDeductionTypeId",
                table: "EmployeeDisciplinaries");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DisciplinaryDeductionTypeId",
                table: "EmployeeDisciplinaries",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeDisciplinaries_DisciplinaryDeductionTypeId",
                table: "EmployeeDisciplinaries",
                column: "DisciplinaryDeductionTypeId");

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeDisciplinaries_DisciplinaryDeductionTypes_DisciplinaryDeductionTypeId",
                table: "EmployeeDisciplinaries",
                column: "DisciplinaryDeductionTypeId",
                principalTable: "DisciplinaryDeductionTypes",
                principalColumn: "Id");
        }
    }
}
