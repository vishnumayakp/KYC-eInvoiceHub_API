namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierEInvoiceInformation
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string SupplierLegalNameForEInvoicing { get; set; } = string.Empty;
        public string? SellerTaxIdentifierTrn { get; set; }
        public string? SellerElectronicAddress { get; set; }
        public string? ElectronicAddressSchemeId { get; set; }
        public string LegalRegistrationIdentifier { get; set; } = string.Empty;
        public string LegalRegistrationIdentifierType { get; set; } = string.Empty;
        public string CountryCode { get; set; } = string.Empty;
        public string? EmirateSubdivisionCode { get; set; }
        public string PreferredEInvoicingContactEmail { get; set; } = string.Empty;
        public string? ErpAccountingSystemUsed { get; set; }
        public string? EInvoicingServiceProvider { get; set; }
        public bool IsPeppolIdAvailable { get; set; }
        public string? PeppolIdEndpointDetails { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
