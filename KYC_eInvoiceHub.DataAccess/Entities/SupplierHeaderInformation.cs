namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierHeaderInformation
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public DateTime? DateSubmitted { get; set; }
        public string? RecipientCustomer { get; set; }
        public string? SupplierReferenceCode { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
