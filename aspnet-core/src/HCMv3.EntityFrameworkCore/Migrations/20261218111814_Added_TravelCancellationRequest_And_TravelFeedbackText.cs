using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HCMv3.Migrations
{
    /// <inheritdoc />
    public partial class Added_TravelCancellationRequest_And_TravelFeedbackText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Feedback",
                table: "TravelFeedbacks",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TravelCancellationRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: true),
                    TravelId = table.Column<int>(type: "int", nullable: false),
                    TravelCancelReasonId = table.Column<int>(type: "int", nullable: true),
                    RequestComments = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    WorkflowRequestId = table.Column<int>(type: "int", nullable: true),
                    WorkflowStatus = table.Column<int>(type: "int", nullable: true),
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
                    table.PrimaryKey("PK_TravelCancellationRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TravelCancellationRequests_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TravelCancellationRequests_TravelCancelReasons_TravelCancelReasonId",
                        column: x => x.TravelCancelReasonId,
                        principalTable: "TravelCancelReasons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TravelCancellationRequests_Travels_TravelId",
                        column: x => x.TravelId,
                        principalTable: "Travels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TravelCancellationRequests_EmployeeId",
                table: "TravelCancellationRequests",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_TravelCancellationRequests_TenantId_TravelId",
                table: "TravelCancellationRequests",
                columns: new[] { "TenantId", "TravelId" });

            migrationBuilder.CreateIndex(
                name: "IX_TravelCancellationRequests_TravelCancelReasonId",
                table: "TravelCancellationRequests",
                column: "TravelCancelReasonId");

            migrationBuilder.CreateIndex(
                name: "IX_TravelCancellationRequests_TravelId",
                table: "TravelCancellationRequests",
                column: "TravelId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TravelCancellationRequests");

            migrationBuilder.DropColumn(
                name: "Feedback",
                table: "TravelFeedbacks");
        }
    }
}
