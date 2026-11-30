namespace KYC_eInvoiceHub.Business.Interfaces
{
    public interface IEmailService
    {
        Task<bool> SendCredentialsEmailAsync(string toEmail, string supplierCode, string temporaryPassword);
    }
}
