namespace KYC_eInvoiceHub.Business.DTOs.Admin
{
    public class ImportFailedRowDto
    {
        public int RowNumber { get; set; }
        public string SupplierCode { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
    }

    public class ImportSummaryDto
    {
        public int TotalRows { get; set; }
        public int CreatedCount { get; set; }
        public int FailedCount { get; set; }
        public List<CreatedCredentialsDto> Created { get; set; } = new();
        public List<ImportFailedRowDto> Failed { get; set; } = new();
    }
}
