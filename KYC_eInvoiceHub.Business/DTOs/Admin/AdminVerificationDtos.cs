using KYC_eInvoiceHub.Business.DTOs.SupplierForm;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;

namespace KYC_eInvoiceHub.Business.DTOs.Admin
{
    public class AdminDashboardStatsDto
    {
        public int Total { get; set; }
        public int Active { get; set; }
        public int PendingSubmissions { get; set; }
        public int UnderReview { get; set; }
        public int Approved { get; set; }
        public int AdditionalInfoRequired { get; set; }
        public int Rejected { get; set; }
        public int NeverLoggedIn { get; set; }
        public int OldestPendingDays { get; set; }
    }

    public class ReviewQueueQueryDto
    {
        public string? Status { get; set; }
        public string? Search { get; set; }
        public DateTime? SubmittedFrom { get; set; }
        public DateTime? SubmittedTo { get; set; }
        public string? SortBy { get; set; } // submittedAt, supplierCode, status
        public string? SortDirection { get; set; } // asc, desc
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class ReviewQueueItemDto
    {
        public int SupplierId { get; set; }
        public string SupplierCode { get; set; } = string.Empty;
        public string SupplierName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? SubmissionReference { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public int DaysWaiting { get; set; }
        public int RiskFlagCount { get; set; }
    }

    public class PagedReviewQueueResponseDto
    {
        public List<ReviewQueueItemDto> Items { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public class RiskFlagDto
    {
        public string Code { get; set; } = string.Empty;
        public string Severity { get; set; } = "Low"; // High, Medium, Low
        public string Message { get; set; } = string.Empty;
        public string RelatedSection { get; set; } = string.Empty;
    }

    /// <summary>Admin-only Section I DTO matching Section 6.11 of PROJECT_REQUIREMENTS.md.</summary>
    public class SectionIDto
    {
        public string? SupplierCategory { get; set; }
        public bool StandardVerificationCompleted { get; set; }
        public bool EnhancedVerificationRequired { get; set; }
        public bool TradeLicenceVerified { get; set; }
        public string TrnVerified { get; set; } = "NA"; // Yes, No, NA
        public bool AddressVerified { get; set; }
        public bool AuthorisedRepresentativeVerified { get; set; }
        public bool BankDetailsVerified { get; set; }
        public bool SupportingDocumentsComplete { get; set; }
        public string PublicSourceReviewCompleted { get; set; } = "NA"; // Yes, No, NA
        public bool SupplierApproved { get; set; }
        public bool AdditionalInformationRequired { get; set; }
        public string? AdditionalInformationDetails { get; set; }
        public bool ReferredForTaxComplianceReview { get; set; }
        public string? PreparedBy { get; set; }
        public string? ReviewedBy { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? Date { get; set; }
        public DateTime? NextReviewDate { get; set; }

        // Optimistic concurrency token & audit info
        public string Version { get; set; } = "0";
        public string? LastSavedByAdmin { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class AdminDocumentMetadataDto
    {
        public int DocumentId { get; set; }
        public string DocumentTypeCode { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string RequirementStatus { get; set; } = string.Empty;
        public bool IsRequiredNow { get; set; }
        public string? OriginalFileName { get; set; }
        public string? ContentType { get; set; }
        public long? FileSizeBytes { get; set; }
        public string UploadStatus { get; set; } = "Pending";
        public DateTime? UploadedAt { get; set; }
        public string? ReviewNote { get; set; }
    }

    public class AdminDeclarationDto
    {
        public bool ConfirmTrueAccurate { get; set; }
        public bool UndertakeNotifyChanges { get; set; }
        public bool UnderstandComplianceUse { get; set; }
        public string AuthorisedSignatoryName { get; set; } = string.Empty;
        public string Designation { get; set; } = string.Empty;
        public DateTime? DeclarationDate { get; set; }
        public bool HasSignature { get; set; }
        public bool HasCompanyStamp { get; set; }
    }

    public class FullDossierResponseDto
    {
        public int SupplierId { get; set; }
        public string SupplierCode { get; set; } = string.Empty;
        public string SupplierName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool StatusTransitionedToUnderReview { get; set; }
        public string? SubmissionReference { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime? ReviewStartedAt { get; set; }
        public int DaysWaiting { get; set; }
        public string? RejectionReason { get; set; }
        public bool IsReadOnly { get; set; }

        public HeaderSectionDto? Header { get; set; }
        public SectionA1Dto? SectionA1 { get; set; }
        public SectionA2Dto? SectionA2 { get; set; }
        public SectionA3Dto? SectionA3 { get; set; }
        public SectionBDto? SectionB { get; set; }
        public SectionCDto? SectionC { get; set; }
        public SectionDDto? SectionD { get; set; }
        public SectionEDto? SectionE { get; set; }
        public SectionFDto? SectionF { get; set; }
        public List<AdminDocumentMetadataDto> Documents { get; set; } = new();
        public AdminDeclarationDto? Declaration { get; set; }
        public SectionIDto SectionI { get; set; } = new();
        public List<RiskFlagDto> RiskFlags { get; set; } = new();
    }

    public class RequestInfoBodyDto
    {
        public string Details { get; set; } = string.Empty;
    }

    public class ApproveSupplierBodyDto
    {
        public string? ApprovedBy { get; set; }
        public DateTime? NextReviewDate { get; set; }
    }

    public class RejectSupplierBodyDto
    {
        public string Reason { get; set; } = string.Empty;
    }

    public class DocumentReviewBodyDto
    {
        public string Decision { get; set; } = string.Empty; // Verified | Rejected
        public string? Note { get; set; }
    }

    public class AuditHistoryItemDto
    {
        public int Id { get; set; }
        public string Action { get; set; } = string.Empty;
        public string PreviousStatus { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
        public string PerformedByRole { get; set; } = string.Empty;
        public int PerformedByUserId { get; set; }
        public string? PerformedByUsername { get; set; }
        public string? Remarks { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class SnapshotSummaryDto
    {
        public int Id { get; set; }
        public int Version { get; set; }
        public string SubmissionReference { get; set; } = string.Empty;
        public DateTime SubmittedAt { get; set; }
        public string DataHash { get; set; } = string.Empty;
    }

    public class AdminActionResultDto
    {
        public int SupplierId { get; set; }
        public string PreviousStatus { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
        public DateTime ActionedAt { get; set; }
    }
}
