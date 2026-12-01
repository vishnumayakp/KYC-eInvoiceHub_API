using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierDocument
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string DocumentTypeCode { get; set; } = string.Empty;
        public string DocumentName { get; set; } = string.Empty;
        public RequirementStatus RequirementStatus { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string StoredFilePath { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public UploadStatus UploadStatus { get; set; } = UploadStatus.Pending;
        public string? ReviewNote { get; set; }
        public DateTime? UploadedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
