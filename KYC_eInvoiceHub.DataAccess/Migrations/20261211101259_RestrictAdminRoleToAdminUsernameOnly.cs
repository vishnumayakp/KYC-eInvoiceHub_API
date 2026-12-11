using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KYC_eInvoiceHub.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class RestrictAdminRoleToAdminUsernameOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [AdminUsers]
SET [Role] = CASE
    WHEN LOWER(LTRIM(RTRIM([Username]))) = N'admin' THEN N'Admin'
    ELSE N'User'
END;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [AdminUsers]
SET [Role] = N'Admin'
WHERE [Role] = N'User';
");
        }
    }
}
