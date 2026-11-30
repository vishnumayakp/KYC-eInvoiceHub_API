namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class AdminUser
    {
        public int AdminUserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public ICollection<SupplierInternalVerification> InternalVerifications { get; set; } = new List<SupplierInternalVerification>();
        public ICollection<Supplier> CreatedSuppliers { get; set; } = new List<Supplier>();
    }
}
