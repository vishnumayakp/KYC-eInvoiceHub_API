namespace KYC_eInvoiceHub.Business.DTOs.Admin
{
    public class CreateSupplierRequestDto
    {
        public string SupplierCode { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string? Email { get; set; }
    }
}
