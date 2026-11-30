using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KYC_eInvoiceHub.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierCredentialFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CreatedByAdminId",
                table: "Suppliers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CredentialsEmailStatus",
                table: "Suppliers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "NotProvided");

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "Suppliers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastLoginAt",
                table: "Suppliers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TempPasswordExpiresAt",
                table: "Suppliers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_CreatedByAdminId",
                table: "Suppliers",
                column: "CreatedByAdminId");

            migrationBuilder.AddForeignKey(
                name: "FK_Suppliers_AdminUsers_CreatedByAdminId",
                table: "Suppliers",
                column: "CreatedByAdminId",
                principalTable: "AdminUsers",
                principalColumn: "AdminUserId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Suppliers_AdminUsers_CreatedByAdminId",
                table: "Suppliers");

            migrationBuilder.DropIndex(
                name: "IX_Suppliers_CreatedByAdminId",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "CreatedByAdminId",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "CredentialsEmailStatus",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "LastLoginAt",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "TempPasswordExpiresAt",
                table: "Suppliers");
        }
    }
}
