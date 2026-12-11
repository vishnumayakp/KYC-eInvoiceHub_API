namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class AdminUserAuditLog
    {
        public int Id { get; set; }
        public int TargetAdminUserId { get; set; }
        public int PerformedByAdminUserId { get; set; }
        public string Action { get; set; } = string.Empty;
        public string? Details { get; set; }
        public DateTime CreatedAt { get; set; }

        public AdminUser TargetAdminUser { get; set; } = null!;
        public AdminUser PerformedByAdminUser { get; set; } = null!;
    }
}
