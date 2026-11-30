using KYC_eInvoiceHub.Business.DTOs.Admin;

namespace KYC_eInvoiceHub.Business.Interfaces
{
    public interface ISupplierAccountService
    {
        Task<CreatedCredentialsDto> CreateAsync(string code, string username, string? email, int? adminId = null);
        Task<CreatedCredentialsDto> ResetPasswordAsync(int supplierId, int? adminId = null);
        Task<CreatedCredentialsDto> ResendCredentialsAsync(int supplierId, int? adminId = null);
        Task<SupplierPagedResultDto> GetPagedAsync(int page, int pageSize, string? search, string? status, bool? isActive, bool? neverLoggedIn);
        Task<SupplierDetailDto?> GetByIdAsync(int id);
        Task<SupplierDetailDto?> UpdateAsync(int id, UpdateSupplierRequestDto dto, int? adminId = null);
        Task<bool> SetActiveStatusAsync(int id, bool isActive, int? adminId = null);
        Task<ImportSummaryDto> ImportFromExcelAsync(Stream fileStream, int? adminId = null);
        Task<byte[]> GenerateTemplateAsync();
        Task<byte[]> ExportCredentialsToExcelAsync(List<ExportCredentialItemDto> credentials);
    }
}
