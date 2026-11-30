namespace KYC_eInvoiceHub.Business.DTOs.Auth
{
    public class SupplierLoginResponseDto
    {
        public string Token { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public bool IsDefaultPassword { get; set; }
        public SupplierInfoDto Supplier { get; set; } = new();
    }

    public class SupplierInfoDto
    {
        public string SupplierCode { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string OverallStatus { get; set; } = string.Empty;
    }
}
