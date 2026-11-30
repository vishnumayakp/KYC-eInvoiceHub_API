namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierSubmissionHistory
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string Action { get; set; } = string.Empty;
        public string PreviousStatus { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
        public string? Remarks { get; set; }
        public string PerformedByRole { get; set; } = string.Empty;
        public int PerformedByUserId { get; set; }
        public DateTime CreatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
