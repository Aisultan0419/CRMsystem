using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMsystem.Migrations
{
    /// <inheritdoc />
    public partial class AddServiceRequestNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "Number",
                table: "ServiceRequests",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "LastServiceRequestNumber",
                table: "Companies",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.Sql("""
                WITH numbered AS (
                    SELECT "CompanyId", "Id",
                        row_number() OVER (PARTITION BY "CompanyId" ORDER BY "CreatedAt", "Id") AS number
                    FROM "ServiceRequests"
                )
                UPDATE "ServiceRequests" AS request
                SET "Number" = numbered.number
                FROM numbered
                WHERE request."CompanyId" = numbered."CompanyId" AND request."Id" = numbered."Id";

                UPDATE "Companies" AS company
                SET "LastServiceRequestNumber" = numbers.last_number
                FROM (
                    SELECT "CompanyId", max("Number") AS last_number
                    FROM "ServiceRequests"
                    GROUP BY "CompanyId"
                ) AS numbers
                WHERE company."Id" = numbers."CompanyId";
                """);

            migrationBuilder.AlterColumn<long>(
                name: "Number",
                table: "ServiceRequests",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceRequests_CompanyId_Number",
                table: "ServiceRequests",
                columns: new[] { "CompanyId", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ServiceRequests_CompanyId_Number",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "Number",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "LastServiceRequestNumber",
                table: "Companies");
        }
    }
}
