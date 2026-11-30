namespace KYC_eInvoiceHub.Business.DTOs.Admin
{
    public class UpdateSupplierRequestDto
    {
        public string Username { get; set; } = string.Empty;
        public string? Email { get; set; }
    }

    public class UpdateStatusRequestDto
    {
        public bool IsActive { get; set; }
    }

    public class ExportCredentialItemDto
    {
        public string SupplierCode { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string TemporaryPassword { get; set; } = string.Empty;
        public string EmailStatus { get; set; } = "NotProvided";
    }
}
