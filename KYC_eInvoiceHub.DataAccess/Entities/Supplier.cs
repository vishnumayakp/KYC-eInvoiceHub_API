using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class Supplier
    {
        public int SupplierId { get; set; }
        public string SupplierCode { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string PasswordHash { get; set; } = string.Empty;
        public bool IsDefaultPassword { get; set; } = true;
        public bool IsActive { get; set; } = true;
        public OverallStatus OverallStatus { get; set; } = OverallStatus.Draft;
        public CredentialsEmailStatus CredentialsEmailStatus { get; set; } = CredentialsEmailStatus.NotProvided;
        public DateTime? LastLoginAt { get; set; }
        public DateTime? TempPasswordExpiresAt { get; set; }
        public int? CreatedByAdminId { get; set; }
        public int FailedLoginCount { get; set; } = 0;
        public DateTime? LockoutEnd { get; set; }
        public DateTime? PasswordChangedAt { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        // Navigation property to AdminUser who created this supplier
        public AdminUser? CreatedByAdmin { get; set; }

        // 1:1 Sectional Navigation Properties
        public SupplierHeaderInformation? HeaderInformation { get; set; }
        public SupplierLegalInformation? LegalInformation { get; set; }
        public SupplierAddressInformation? AddressInformation { get; set; }
        public SupplierEInvoiceInformation? EInvoiceInformation { get; set; }
        public SupplierRiskInformation? RiskInformation { get; set; }
        public SupplierBusinessProfile? BusinessProfile { get; set; }
        public SupplierBankInformation? BankInformation { get; set; }
        public SupplierEnhancedVerification? EnhancedVerification { get; set; }
        public SupplierDeclaration? Declaration { get; set; }
        public SupplierInternalVerification? InternalVerification { get; set; }

        // 1:N Sectional & Workflow Navigation Properties
        public ICollection<SupplierRepresentative> Representatives { get; set; } = new List<SupplierRepresentative>();
        public ICollection<SupplierDocument> Documents { get; set; } = new List<SupplierDocument>();
        public ICollection<SupplierSectionStatus> SectionStatuses { get; set; } = new List<SupplierSectionStatus>();
        public ICollection<SupplierSubmissionHistory> SubmissionHistory { get; set; } = new List<SupplierSubmissionHistory>();
        public ICollection<SupplierSubmissionSnapshot> SubmissionSnapshots { get; set; } = new List<SupplierSubmissionSnapshot>();
    }
}
