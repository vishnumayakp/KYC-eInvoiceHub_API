namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierAddressInformation
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string RegisteredAddress { get; set; } = string.Empty;
        public string ActualPlaceOfBusiness { get; set; } = string.Empty;
        public string AddressLine1 { get; set; } = string.Empty;
        public string? AddressLine2 { get; set; }
        public string City { get; set; } = string.Empty;
        public string EmirateStateProvince { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string? PostalCode { get; set; }
        public string? POBox { get; set; }
        public bool IsActualSameAsRegistered { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
