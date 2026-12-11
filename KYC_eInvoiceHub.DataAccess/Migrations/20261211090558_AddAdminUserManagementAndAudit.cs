using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KYC_eInvoiceHub.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddAdminUserManagementAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AdminUsers_Email",
                table: "AdminUsers");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "AdminUsers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastLoginAt",
                table: "AdminUsers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AdminUserAuditLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TargetAdminUserId = table.Column<int>(type: "int", nullable: false),
                    PerformedByAdminUserId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminUserAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminUserAuditLogs_AdminUsers_PerformedByAdminUserId",
                        column: x => x.PerformedByAdminUserId,
                        principalTable: "AdminUsers",
                        principalColumn: "AdminUserId");
                    table.ForeignKey(
                        name: "FK_AdminUserAuditLogs_AdminUsers_TargetAdminUserId",
                        column: x => x.TargetAdminUserId,
                        principalTable: "AdminUsers",
                        principalColumn: "AdminUserId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdminUsers_Email",
                table: "AdminUsers",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL AND [Email] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_AdminUserAuditLogs_CreatedAt",
                table: "AdminUserAuditLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AdminUserAuditLogs_PerformedByAdminUserId",
                table: "AdminUserAuditLogs",
                column: "PerformedByAdminUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminUserAuditLogs_TargetAdminUserId",
                table: "AdminUserAuditLogs",
                column: "TargetAdminUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdminUserAuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AdminUsers_Email",
                table: "AdminUsers");

            migrationBuilder.DropColumn(
                name: "LastLoginAt",
                table: "AdminUsers");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "AdminUsers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdminUsers_Email",
                table: "AdminUsers",
                column: "Email",
                unique: true);
        }
    }
}
