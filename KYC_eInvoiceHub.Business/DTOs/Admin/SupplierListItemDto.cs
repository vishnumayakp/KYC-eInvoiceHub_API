namespace KYC_eInvoiceHub.Business.DTOs.Admin
{
    public class SupplierListItemDto
    {
        public int SupplierId { get; set; }
        public string SupplierCode { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string OverallStatus { get; set; } = string.Empty;
        public string CredentialsEmailStatus { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool IsDefaultPassword { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class SupplierPagedResultDto
    {
        public List<SupplierListItemDto> Items { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }
}
