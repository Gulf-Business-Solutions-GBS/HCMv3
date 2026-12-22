using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HCMv3.Migrations
{
    /// <inheritdoc />
    public partial class Added_TimeEventDataSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TimeEventDataSourceId",
                table: "AccessUnits",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TimeEventDataSources",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    TimeAttAPIId = table.Column<int>(type: "int", nullable: true),
                    Locked = table.Column<int>(type: "int", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorUserId = table.Column<long>(type: "bigint", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierUserId = table.Column<long>(type: "bigint", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeleterUserId = table.Column<long>(type: "bigint", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimeEventDataSources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TimeEventDataSources_TimeAttAPIs_TimeAttAPIId",
                        column: x => x.TimeAttAPIId,
                        principalTable: "TimeAttAPIs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccessUnits_TimeEventDataSourceId",
                table: "AccessUnits",
                column: "TimeEventDataSourceId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeEventDataSources_TenantId_Code",
                table: "TimeEventDataSources",
                columns: new[] { "TenantId", "Code" });

            migrationBuilder.CreateIndex(
                name: "IX_TimeEventDataSources_TimeAttAPIId",
                table: "TimeEventDataSources",
                column: "TimeAttAPIId");

            migrationBuilder.AddForeignKey(
                name: "FK_AccessUnits_TimeEventDataSources_TimeEventDataSourceId",
                table: "AccessUnits",
                column: "TimeEventDataSourceId",
                principalTable: "TimeEventDataSources",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AccessUnits_TimeEventDataSources_TimeEventDataSourceId",
                table: "AccessUnits");

            migrationBuilder.DropTable(
                name: "TimeEventDataSources");

            migrationBuilder.DropIndex(
                name: "IX_AccessUnits_TimeEventDataSourceId",
                table: "AccessUnits");

            migrationBuilder.DropColumn(
                name: "TimeEventDataSourceId",
                table: "AccessUnits");
        }
    }
}
