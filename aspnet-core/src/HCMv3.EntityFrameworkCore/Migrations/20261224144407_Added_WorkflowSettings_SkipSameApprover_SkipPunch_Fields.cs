using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HCMv3.Migrations
{
    /// <inheritdoc />
    public partial class Added_WorkflowSettings_SkipSameApprover_SkipPunch_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SkipIfSameApprover",
                table: "ManageWorkflowSettingses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SkipPunchAllowBackDatedDays",
                table: "ManageWorkflowSettingses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SkipPunchNoOfTimesPerMonth",
                table: "ManageWorkflowSettingses",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SkipIfSameApprover",
                table: "ManageWorkflowSettingses");

            migrationBuilder.DropColumn(
                name: "SkipPunchAllowBackDatedDays",
                table: "ManageWorkflowSettingses");

            migrationBuilder.DropColumn(
                name: "SkipPunchNoOfTimesPerMonth",
                table: "ManageWorkflowSettingses");
        }
    }
}
