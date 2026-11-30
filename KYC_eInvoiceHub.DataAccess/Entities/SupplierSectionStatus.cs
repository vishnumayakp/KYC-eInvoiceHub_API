using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierSectionStatus
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string SectionCode { get; set; } = string.Empty;
        public SectionStatus Status { get; set; } = SectionStatus.NotStarted;
        public DateTime? LastSavedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
