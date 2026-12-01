using KYC_eInvoiceHub.Business.Validation;

namespace KYC_eInvoiceHub.Business.DTOs.SupplierForm
{
    public class SectionValidationErrorDto
    {
        public string Field { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    public class SectionSubmissionReportDto
    {
        public string SectionCode { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public bool IsComplete { get; set; }
        public List<SectionValidationErrorDto> Errors { get; set; } = new();
    }

    public class MissingDocumentDto
    {
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }

    public class SubmissionValidationReportDto
    {
        public bool CanSubmit { get; set; }
        public List<SectionSubmissionReportDto> Sections { get; set; } = new();
        public List<MissingDocumentDto> MissingDocuments { get; set; } = new();
        public List<CrossSectionIssue> CrossSectionErrors { get; set; } = new();
        public List<CrossSectionIssue> Warnings { get; set; } = new();
    }

    public class SubmitFormResponseDto
    {
        public string SubmissionReference { get; set; } = string.Empty;
        public DateTime SubmittedAt { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class SubmissionSnapshotRecordDto
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public int Version { get; set; }
        public string SubmissionReference { get; set; } = string.Empty;
        public DateTime SubmittedAt { get; set; }
        public string DataJson { get; set; } = string.Empty;
        public string DataHash { get; set; } = string.Empty;
    }
}

