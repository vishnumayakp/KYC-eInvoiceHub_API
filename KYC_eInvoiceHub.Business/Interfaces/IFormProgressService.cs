using KYC_eInvoiceHub.Business.DTOs.SupplierForm;

namespace KYC_eInvoiceHub.Business.Interfaces
{
    public interface IFormProgressService
    {
        /// <summary>Loads the supplier's section-status rows, creating any missing NotStarted rows.</summary>
        Task<List<KYC_eInvoiceHub.DataAccess.Entities.SupplierSectionStatus>> EnsureSectionStatusesAsync(int supplierId, CancellationToken cancellationToken = default);

        Task<FormStatusResponseDto> GetFormStatusAsync(int supplierId, CancellationToken cancellationToken = default);

        Task<FormSkeletonResponseDto> GetFormSkeletonAsync(int supplierId, CancellationToken cancellationToken = default);
    }
}
