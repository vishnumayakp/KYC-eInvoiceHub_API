namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierBusinessProfile
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string NatureOfBusiness { get; set; } = string.Empty;
        public string MainProductsServices { get; set; } = string.Empty;
        public string MainBusinessActivities { get; set; } = string.Empty;
        public decimal ExpectedAnnualTransactionValue { get; set; }
        public string ExpectedTransactionFrequency { get; set; } = string.Empty;
        public string CurrencyNormallyUsed { get; set; } = string.Empty;
        public string MainCountriesOfOperation { get; set; } = string.Empty;
        public bool ActsAsIntermediary { get; set; }
        public string? IntermediaryCommercialReason { get; set; }
        public bool UsesThirdPartyPaymentAccounts { get; set; }
        public string? ThirdPartyPaymentExplanation { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
