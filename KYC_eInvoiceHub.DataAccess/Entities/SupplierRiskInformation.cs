namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierRiskInformation
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public bool IsActualPlaceCompatible { get; set; }
        public string? ActualPlaceCompatibleDetails { get; set; }
        public bool CanBeVerified { get; set; }
        public string? CanBeVerifiedDetails { get; set; }
        public bool ChangedAddressMoreThanTwice { get; set; }
        public string? ChangedAddressDetails { get; set; }
        public bool ChangedKeyEmployeesMoreThanTwice { get; set; }
        public string? ChangedKeyEmployeesDetails { get; set; }
        public bool DisproportionateTransactions { get; set; }
        public string? DisproportionateTransactionsDetails { get; set; }
        public string? CommercialExplanation { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
