namespace KYC_eInvoiceHub.Business.DTOs.Auth
{
    public class SupplierMeResponseDto
    {
        public string SupplierCode { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string OverallStatus { get; set; } = string.Empty;
        public DateTime? LastLoginAt { get; set; }
        public int CompletionPercent { get; set; }
        public int CompletedCount { get; set; }
        public int TotalSections { get; set; }
        public string? SubmissionReference { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? AdminRemarks { get; set; }
        public List<SectionStatusItemDto> SectionStatuses { get; set; } = new();
    }

    public class SectionStatusItemDto
    {
        public string SectionCode { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }
}
