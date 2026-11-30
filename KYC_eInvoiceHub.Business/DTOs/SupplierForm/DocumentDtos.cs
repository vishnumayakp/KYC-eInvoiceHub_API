namespace KYC_eInvoiceHub.Business.DTOs.SupplierForm
{
    public class DocumentItemDto
    {
        public int ItemNumber { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Hint { get; set; } = string.Empty;
        public string Requirement { get; set; } = string.Empty; // "Required" | "Conditional" | "Optional"
        public bool IsRequiredNow { get; set; }
        public DocumentMetadataDto? Document { get; set; }
    }

    public class DocumentMetadataDto
    {
        public int Id { get; set; }
        public string DocumentTypeCode { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public string UploadStatus { get; set; } = string.Empty;
        public DateTime? UploadedAt { get; set; }
    }

    public class SectionGResponseDto
    {
        public int TotalItems { get; set; }
        public int RequiredCount { get; set; }
        public int UploadedRequiredCount { get; set; }
        public bool AllRequiredUploaded { get; set; }
        public List<DocumentItemDto> Items { get; set; } = new();
    }

    public class UploadSignatureDto
    {
        public string? Base64Image { get; set; }
    }

    public class FileStreamResultDto
    {
        public Stream Stream { get; set; } = null!;
        public string ContentType { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
    }
}
