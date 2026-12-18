using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMsystem.Migrations
{
    /// <inheritdoc />
    public partial class RequestPhotoCleanup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "TerminalStatusAt",
                table: "ServiceRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "ServiceRequestId",
                table: "ServiceRequestMedia",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                table: "ServiceRequestMedia",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceRequests_CompanyId_Status_TerminalStatusAt",
                table: "ServiceRequests",
                columns: new[] { "CompanyId", "Status", "TerminalStatusAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceRequestMedia_CompanyId_CreatedAt",
                table: "ServiceRequestMedia",
                columns: new[] { "CompanyId", "CreatedAt" },
                filter: "\"ServiceRequestId\" IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceRequestMedia_Companies_CompanyId",
                table: "ServiceRequestMedia",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Only a recorded status change proves the start of the current terminal episode.
            // Later events (e.g. bay release) with the same status must not restart retention.
            migrationBuilder.Sql("""
                WITH history AS (
                    SELECT "CompanyId", "ServiceRequestId", "Id", "Status", "CreatedAt",
                        lag("Status") OVER (PARTITION BY "CompanyId", "ServiceRequestId" ORDER BY "CreatedAt", "Id") AS previous
                    FROM "ServiceRequestEvent"
                ), latest_transition AS (
                    SELECT DISTINCT ON ("CompanyId", "ServiceRequestId") * FROM history
                    WHERE previous IS NOT NULL AND previous <> "Status"
                    ORDER BY "CompanyId", "ServiceRequestId", "CreatedAt" DESC, "Id" DESC
                )
                UPDATE "ServiceRequests" r SET "TerminalStatusAt" = t."CreatedAt"
                FROM latest_transition t
                WHERE r."CompanyId" = t."CompanyId" AND r."Id" = t."ServiceRequestId"
                    AND r."Status" = t."Status" AND r."Status" IN (3,4,5)
                    AND NOT EXISTS (
                        SELECT 1 FROM "ServiceRequestEvent" e
                        WHERE e."CompanyId" = r."CompanyId" AND e."ServiceRequestId" = r."Id"
                        GROUP BY e."CreatedAt" HAVING count(DISTINCT e."Status") > 1
                    );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "ServiceRequestMedia" WHERE "ServiceRequestId" IS NULL) THEN
                        RAISE EXCEPTION 'Cannot downgrade while pending photo uploads exist; retain their tracking records until cleanup completes.';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_ServiceRequestMedia_Companies_CompanyId",
                table: "ServiceRequestMedia");

            migrationBuilder.DropIndex(
                name: "IX_ServiceRequests_CompanyId_Status_TerminalStatusAt",
                table: "ServiceRequests");

            migrationBuilder.DropIndex(
                name: "IX_ServiceRequestMedia_CompanyId_CreatedAt",
                table: "ServiceRequestMedia");

            migrationBuilder.DropColumn(
                name: "TerminalStatusAt",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "ServiceRequestMedia");

            migrationBuilder.AlterColumn<Guid>(
                name: "ServiceRequestId",
                table: "ServiceRequestMedia",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
