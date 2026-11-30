using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KYC_eInvoiceHub.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierAuthFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedLoginCount",
                table: "Suppliers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "LockoutEnd",
                table: "Suppliers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordChangedAt",
                table: "Suppliers",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FailedLoginCount",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "LockoutEnd",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "PasswordChangedAt",
                table: "Suppliers");
        }
    }
}
