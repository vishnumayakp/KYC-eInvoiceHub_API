namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierLegalInformation
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string LegalName { get; set; } = string.Empty;
        public string? TradingName { get; set; }
        public string LegalForm { get; set; } = string.Empty;
        public string CountryOfIncorporation { get; set; } = string.Empty;
        public string TradeLicenceNumber { get; set; } = string.Empty;
        public string LicenceIssuingAuthority { get; set; } = string.Empty;
        public DateTime LicenceIssueDate { get; set; }
        public DateTime LicenceExpiryDate { get; set; }
        public string? CertificateOfIncorporationNumber { get; set; }
        public string CorporateTaxNumber { get; set; } = string.Empty;
        public bool IsVatRegistered { get; set; }
        public string? VatRegistrationNumber { get; set; }
        public string Website { get; set; } = string.Empty;
        public string MainTelephoneNumber { get; set; } = string.Empty;
        public string GeneralEmailAddress { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
