using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HCMv3.Migrations
{
    /// <inheritdoc />
    public partial class Added_TimeSettings_RosterPlanner_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowBackdatedRosterChange",
                table: "ManageTimeSettingses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "BackdatedRosterChangeDays",
                table: "ManageTimeSettingses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "HideDutyTimingsOnRosterPlanner",
                table: "ManageTimeSettingses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ReadonlyFiltersInRosterPlanner",
                table: "ManageTimeSettingses",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AllowBackdatedRosterChange",
                table: "ManageTimeSettingses");

            migrationBuilder.DropColumn(
                name: "BackdatedRosterChangeDays",
                table: "ManageTimeSettingses");

            migrationBuilder.DropColumn(
                name: "HideDutyTimingsOnRosterPlanner",
                table: "ManageTimeSettingses");

            migrationBuilder.DropColumn(
                name: "ReadonlyFiltersInRosterPlanner",
                table: "ManageTimeSettingses");
        }
    }
}
