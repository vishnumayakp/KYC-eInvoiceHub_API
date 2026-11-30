namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierBankInformation
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string BankName { get; set; } = string.Empty;
        public string BankCountry { get; set; } = string.Empty;
        public string AccountHolderName { get; set; } = string.Empty;
        public string IBAN { get; set; } = string.Empty;
        public string? AccountNumber { get; set; }
        public string SwiftBic { get; set; } = string.Empty;
        public string Currency { get; set; } = string.Empty;
        public bool BelongsToSupplierForBusiness { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
