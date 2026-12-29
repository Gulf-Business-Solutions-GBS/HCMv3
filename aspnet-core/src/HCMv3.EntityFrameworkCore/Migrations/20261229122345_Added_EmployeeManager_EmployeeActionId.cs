using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HCMv3.Migrations
{
    /// <inheritdoc />
    public partial class Added_EmployeeManager_EmployeeActionId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EmployeeActionId",
                table: "EmployeeManagers",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeManagers_EmployeeActionId",
                table: "EmployeeManagers",
                column: "EmployeeActionId");

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeManagers_EmployeeActions_EmployeeActionId",
                table: "EmployeeManagers",
                column: "EmployeeActionId",
                principalTable: "EmployeeActions",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeManagers_EmployeeActions_EmployeeActionId",
                table: "EmployeeManagers");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeManagers_EmployeeActionId",
                table: "EmployeeManagers");

            migrationBuilder.DropColumn(
                name: "EmployeeActionId",
                table: "EmployeeManagers");
        }
    }
}
