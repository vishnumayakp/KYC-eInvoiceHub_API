using KYC_eInvoiceHub.DataAccess.Entities;

namespace KYC_eInvoiceHub.Business.Interfaces
{
    public interface IJwtTokenService
    {
        (string Token, DateTime ExpiresAt) GenerateAdminToken(AdminUser admin);
        (string Token, DateTime ExpiresAt) GenerateSupplierToken(Supplier supplier);
    }
}

