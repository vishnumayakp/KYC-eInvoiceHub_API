namespace KYC_eInvoiceHub.Business.DTOs.Auth
{
    public class ChangeDefaultPasswordRequestDto
    {
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
