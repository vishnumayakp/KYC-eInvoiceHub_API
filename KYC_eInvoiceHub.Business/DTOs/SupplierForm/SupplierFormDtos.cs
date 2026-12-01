using KYC_eInvoiceHub.Business.Validation;

namespace KYC_eInvoiceHub.Business.DTOs.SupplierForm
{
    /// <summary>One form section as seen by the supplier. Never contains Section I data.</summary>
    public class SectionSummaryDto
    {
        public string SectionCode { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Status { get; set; } = "NotStarted";
        public DateTime? LastSavedAt { get; set; }
    }

    public class MissingSectionDto
    {
        public string SectionCode { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }

    public class CompletionResult
    {
        public int CompletedCount { get; set; }
        public int TotalSections { get; set; }
        public int CompletionPercent { get; set; }
    }

    /// <summary>GET /api/supplier/form/status</summary>
    public class FormStatusResponseDto
    {
        public string OverallStatus { get; set; } = string.Empty;
        public int CompletionPercent { get; set; }
        public int CompletedCount { get; set; }
        public int TotalSections { get; set; }
        public bool CanSubmit { get; set; }
        public List<MissingSectionDto> MissingSections { get; set; } = new();
        public List<SectionSummaryDto> Sections { get; set; } = new();
        public string? AdminRemarks { get; set; }
        public string? SubmissionReference { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public List<MissingDocumentDto> MissingDocuments { get; set; } = new();
        public List<CrossSectionIssue> CrossSectionErrors { get; set; } = new();
        public List<CrossSectionIssue> Warnings { get; set; } = new();
        public SubmissionValidationReportDto? Report { get; set; }
    }

    /// <summary>GET /api/supplier/form</summary>
    public class FormSkeletonResponseDto
    {
        public string SupplierCode { get; set; } = string.Empty;
        public string SupplierName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public DateTime? LastLoginAt { get; set; }
        public string RecipientCustomer { get; set; } = string.Empty;
        public string OverallStatus { get; set; } = string.Empty;
        public bool IsLocked { get; set; }
        public string? SubmissionReference { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? AdminRemarks { get; set; }
        public List<SectionSummaryDto> Sections { get; set; } = new();
        public Sections.FullFormDataDto? Data { get; set; }
    }
}
