using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KYC_eInvoiceHub.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddSubmissionSnapshotsAndAdminVerificationColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "SupplierInternalVerifications",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewStartedAt",
                table: "SupplierInternalVerifications",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReviewedByAdminId",
                table: "SupplierInternalVerifications",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "SupplierInternalVerifications",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNote",
                table: "SupplierDocuments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SupplierSubmissionSnapshots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    SubmissionReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DataJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DataHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierSubmissionSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierSubmissionSnapshots_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierInternalVerifications_ReviewedByAdminId",
                table: "SupplierInternalVerifications",
                column: "ReviewedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierSubmissionSnapshots_SubmissionReference",
                table: "SupplierSubmissionSnapshots",
                column: "SubmissionReference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierSubmissionSnapshots_SupplierId_Version",
                table: "SupplierSubmissionSnapshots",
                columns: new[] { "SupplierId", "Version" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierInternalVerifications_AdminUsers_ReviewedByAdminId",
                table: "SupplierInternalVerifications",
                column: "ReviewedByAdminId",
                principalTable: "AdminUsers",
                principalColumn: "AdminUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SupplierInternalVerifications_AdminUsers_ReviewedByAdminId",
                table: "SupplierInternalVerifications");

            migrationBuilder.DropTable(
                name: "SupplierSubmissionSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_SupplierInternalVerifications_ReviewedByAdminId",
                table: "SupplierInternalVerifications");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "SupplierInternalVerifications");

            migrationBuilder.DropColumn(
                name: "ReviewStartedAt",
                table: "SupplierInternalVerifications");

            migrationBuilder.DropColumn(
                name: "ReviewedByAdminId",
                table: "SupplierInternalVerifications");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "SupplierInternalVerifications");

            migrationBuilder.DropColumn(
                name: "ReviewNote",
                table: "SupplierDocuments");
        }
    }
}
