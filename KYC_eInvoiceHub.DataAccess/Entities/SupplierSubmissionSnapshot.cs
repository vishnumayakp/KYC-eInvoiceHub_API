namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierSubmissionSnapshot
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public int Version { get; set; }
        public string SubmissionReference { get; set; } = string.Empty;
        public DateTime SubmittedAt { get; set; }
        public string DataJson { get; set; } = string.Empty;
        public string DataHash { get; set; } = string.Empty;

        public Supplier Supplier { get; set; } = null!;
    }
}
