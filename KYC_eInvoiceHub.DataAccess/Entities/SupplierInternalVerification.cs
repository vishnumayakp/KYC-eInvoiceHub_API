using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierInternalVerification
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string? SupplierCategory { get; set; }
        public bool StandardVerificationCompleted { get; set; }
        public bool EnhancedVerificationRequired { get; set; }
        public bool TradeLicenceVerified { get; set; }
        public TriStateOption TrnVerified { get; set; }
        public bool AddressVerified { get; set; }
        public bool AuthorisedRepresentativeVerified { get; set; }
        public bool BankDetailsVerified { get; set; }
        public bool SupportingDocumentsComplete { get; set; }
        public TriStateOption PublicSourceReviewCompleted { get; set; }
        public bool SupplierApproved { get; set; }
        public bool AdditionalInformationRequired { get; set; }
        public string? AdditionalInformationDetails { get; set; }
        public bool ReferredForTaxComplianceReview { get; set; }
        public string? PreparedBy { get; set; }
        public string? ReviewedBy { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? ReviewDate { get; set; }
        public DateTime? NextReviewDate { get; set; }
        public string? RejectionReason { get; set; }
        public DateTime? ReviewStartedAt { get; set; }
        public int? ReviewedByAdminId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
        public int? UpdatedByAdminId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
        public AdminUser? UpdatedByAdmin { get; set; }
        public AdminUser? ReviewedByAdmin { get; set; }
    }
}
