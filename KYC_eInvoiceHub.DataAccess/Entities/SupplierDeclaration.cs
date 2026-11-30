namespace KYC_eInvoiceHub.DataAccess.Entities
{
    public class SupplierDeclaration
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public bool ConfirmTrueAccurate { get; set; }
        public bool UndertakeNotifyChanges { get; set; }
        public bool UnderstandComplianceUse { get; set; }
        public string AuthorisedSignatoryName { get; set; } = string.Empty;
        public string Designation { get; set; } = string.Empty;
        public string SignatureFilePath { get; set; } = string.Empty;
        public DateTime DeclarationDate { get; set; }
        public string CompanyStampFilePath { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Supplier Supplier { get; set; } = null!;
    }
}
