using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm;

namespace KYC_eInvoiceHub.Business.Interfaces
{
    public interface IAdminVerificationService
    {
        Task<AdminDashboardStatsDto> GetDashboardStatsAsync(CancellationToken cancellationToken = default);
        Task<PagedReviewQueueResponseDto> GetSubmittedQueueAsync(ReviewQueueQueryDto query, CancellationToken cancellationToken = default);
        Task<FullDossierResponseDto> GetFullDossierAsync(int supplierId, int adminUserId, CancellationToken cancellationToken = default);
        Task<SectionIDto> SaveSectionIAsync(int supplierId, int adminUserId, SectionIDto dto, CancellationToken cancellationToken = default);
        Task<AdminActionResultDto> RequestInfoAsync(int supplierId, int adminUserId, RequestInfoBodyDto dto, CancellationToken cancellationToken = default);
        Task<AdminActionResultDto> ApproveAsync(int supplierId, int adminUserId, ApproveSupplierBodyDto? dto, CancellationToken cancellationToken = default);
        Task<AdminActionResultDto> RejectAsync(int supplierId, int adminUserId, RejectSupplierBodyDto dto, CancellationToken cancellationToken = default);
        Task<AdminDocumentMetadataDto> ReviewDocumentAsync(int supplierId, int documentId, int adminUserId, DocumentReviewBodyDto dto, CancellationToken cancellationToken = default);
        Task<List<AuditHistoryItemDto>> GetHistoryAsync(int supplierId, CancellationToken cancellationToken = default);
        Task<List<SnapshotSummaryDto>> GetSnapshotsAsync(int supplierId, CancellationToken cancellationToken = default);
        Task<SubmissionSnapshotRecordDto?> GetSnapshotByVersionAsync(int supplierId, int version, CancellationToken cancellationToken = default);
    }

    public class ReviewClosedException : Exception
    {
        public ReviewClosedException(string message = "This supplier review is closed and Section I is read-only.") : base(message) { }
    }

    public class PrerequisitesNotMetException : Exception
    {
        public IReadOnlyList<string> UnmetPrerequisites { get; }

        public PrerequisitesNotMetException(IReadOnlyList<string> unmetPrerequisites)
            : base("Approval prerequisites are not met.")
        {
            UnmetPrerequisites = unmetPrerequisites;
        }
    }
}
