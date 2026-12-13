using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMsystem.Migrations
{
    /// <inheritdoc />
    public partial class ClientRequestAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "ClientTokenHash",
                table: "ServiceRequests",
                type: "bytea",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProposalId",
                table: "ServiceRequests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientMessage",
                table: "ServiceRequestEvent",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClientTokenHash",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "ProposalId",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "ClientMessage",
                table: "ServiceRequestEvent");
        }
    }
}
