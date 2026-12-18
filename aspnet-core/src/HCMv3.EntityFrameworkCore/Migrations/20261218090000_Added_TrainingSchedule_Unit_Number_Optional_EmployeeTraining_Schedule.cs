using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HCMv3.Migrations
{
    /// <inheritdoc />
    public partial class Added_TrainingSchedule_Unit_Number_Optional_EmployeeTraining_Schedule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeTrainings_TrainingSchedules_TrainingScheduleId",
                table: "EmployeeTrainings");

            migrationBuilder.AddColumn<double>(
                name: "Number",
                table: "TrainingSchedules",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            // 0 = Hours, the legacy default.
            migrationBuilder.AddColumn<int>(
                name: "Unit",
                table: "TrainingSchedules",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<int>(
                name: "TrainingScheduleId",
                table: "EmployeeTrainings",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeTrainings_TrainingSchedules_TrainingScheduleId",
                table: "EmployeeTrainings",
                column: "TrainingScheduleId",
                principalTable: "TrainingSchedules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeTrainings_TrainingSchedules_TrainingScheduleId",
                table: "EmployeeTrainings");

            migrationBuilder.DropColumn(
                name: "Number",
                table: "TrainingSchedules");

            migrationBuilder.DropColumn(
                name: "Unit",
                table: "TrainingSchedules");

            migrationBuilder.AlterColumn<int>(
                name: "TrainingScheduleId",
                table: "EmployeeTrainings",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeTrainings_TrainingSchedules_TrainingScheduleId",
                table: "EmployeeTrainings",
                column: "TrainingScheduleId",
                principalTable: "TrainingSchedules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
