using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierEnhancedVerification
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public YesNoNaOption Threshold375kMet { get; set; }
        public YesNoNaOption UaeBankConfirmationAttached { get; set; }
        public YesNoNaOption PublicWebsiteAvailable { get; set; }
        public YesNoNaOption ClientReferencesAvailable { get; set; }
        public YesNoNaOption PublicInfoReviewed { get; set; }
        public YesNoNaOption AdverseInfoIdentified { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
