using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;

namespace KYC_eInvoiceHub.Business.Interfaces
{
    public interface ISectionService<TDto> where TDto : BaseSectionDto
    {
        Task<TDto> GetAsync(int supplierId, CancellationToken cancellationToken = default);
        Task<TDto> SaveAsync(int supplierId, TDto dto, CancellationToken cancellationToken = default);
    }

    public class FormLockedException : Exception
    {
        public FormLockedException(string message = "Your form has been submitted and is locked while under review.") : base(message) { }
    }

    public class ConcurrencyException : Exception
    {
        public ConcurrencyException(string message = "The section was modified by another session. Please reload and try again.") : base(message) { }
    }
}
