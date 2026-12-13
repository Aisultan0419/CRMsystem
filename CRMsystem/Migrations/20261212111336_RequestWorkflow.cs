using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMsystem.Migrations
{
    /// <inheritdoc />
    public partial class RequestWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PlannedEndAt",
                table: "ServiceRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PlannedStartAt",
                table: "ServiceRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProposalType",
                table: "ServiceRequests",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ServiceBayId",
                table: "ServiceRequests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OccupiedByRequestId",
                table: "ServiceBays",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Users_CompanyId_Id",
                table: "Users",
                columns: new[] { "CompanyId", "Id" });

            migrationBuilder.CreateTable(
                name: "ServiceRequestEmployee",
                columns: table => new
                {
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceRequestEmployee", x => new { x.CompanyId, x.ServiceRequestId, x.EmployeeId });
                    table.ForeignKey(
                        name: "FK_ServiceRequestEmployee_ServiceRequests_CompanyId_ServiceReq~",
                        columns: x => new { x.CompanyId, x.ServiceRequestId },
                        principalTable: "ServiceRequests",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ServiceRequestEmployee_Users_CompanyId_EmployeeId",
                        columns: x => new { x.CompanyId, x.EmployeeId },
                        principalTable: "Users",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ServiceRequestEvent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Message = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ProposalType = table.Column<int>(type: "integer", nullable: true),
                    PlannedStartAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PlannedEndAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceRequestEvent", x => new { x.CompanyId, x.Id });
                    table.ForeignKey(
                        name: "FK_ServiceRequestEvent_ServiceRequests_CompanyId_ServiceReques~",
                        columns: x => new { x.CompanyId, x.ServiceRequestId },
                        principalTable: "ServiceRequests",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ServiceRequestEvent_Users_CompanyId_EmployeeId",
                        columns: x => new { x.CompanyId, x.EmployeeId },
                        principalTable: "Users",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                INSERT INTO "ServiceRequestEvent" ("CompanyId","Id","ServiceRequestId","Status","CreatedAt","Message")
                SELECT "CompanyId",gen_random_uuid(),"Id",0,"CreatedAt",'Заявка создана.' FROM "ServiceRequests";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceRequests_CompanyId_ServiceBayId",
                table: "ServiceRequests",
                columns: new[] { "CompanyId", "ServiceBayId" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceBays_CompanyId_OccupiedByRequestId",
                table: "ServiceBays",
                columns: new[] { "CompanyId", "OccupiedByRequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceRequestEmployee_CompanyId_EmployeeId",
                table: "ServiceRequestEmployee",
                columns: new[] { "CompanyId", "EmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceRequestEvent_CompanyId_EmployeeId",
                table: "ServiceRequestEvent",
                columns: new[] { "CompanyId", "EmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceRequestEvent_CompanyId_ServiceRequestId",
                table: "ServiceRequestEvent",
                columns: new[] { "CompanyId", "ServiceRequestId" });

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceBays_ServiceRequests_CompanyId_OccupiedByRequestId",
                table: "ServiceBays",
                columns: new[] { "CompanyId", "OccupiedByRequestId" },
                principalTable: "ServiceRequests",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceRequests_ServiceBays_CompanyId_ServiceBayId",
                table: "ServiceRequests",
                columns: new[] { "CompanyId", "ServiceBayId" },
                principalTable: "ServiceBays",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ServiceBays_ServiceRequests_CompanyId_OccupiedByRequestId",
                table: "ServiceBays");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceRequests_ServiceBays_CompanyId_ServiceBayId",
                table: "ServiceRequests");

            migrationBuilder.DropTable(
                name: "ServiceRequestEmployee");

            migrationBuilder.DropTable(
                name: "ServiceRequestEvent");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Users_CompanyId_Id",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_ServiceRequests_CompanyId_ServiceBayId",
                table: "ServiceRequests");

            migrationBuilder.DropIndex(
                name: "IX_ServiceBays_CompanyId_OccupiedByRequestId",
                table: "ServiceBays");

            migrationBuilder.DropColumn(
                name: "PlannedEndAt",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "PlannedStartAt",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "ProposalType",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "ServiceBayId",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "OccupiedByRequestId",
                table: "ServiceBays");
        }
    }
}
