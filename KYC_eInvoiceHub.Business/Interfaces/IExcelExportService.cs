using KYC_eInvoiceHub.Business.DTOs.Admin;

namespace KYC_eInvoiceHub.Business.Interfaces
{
    public enum ExportAudience
    {
        Supplier,
        Admin
    }

    public sealed record ExcelExportResult(byte[] Content, string FileName);

    public class ExportNotAvailableException : Exception
    {
        public string ErrorCode { get; }

        public ExportNotAvailableException(string message, string errorCode = "EXPORT_NOT_AVAILABLE")
            : base(message)
        {
            ErrorCode = errorCode;
        }
    }

    public class ExportTooLargeException : Exception
    {
        public string ErrorCode { get; }
        public int RowCount { get; }
        public int MaxRows { get; }

        public ExportTooLargeException(int rowCount, int maxRows, string errorCode = "EXPORT_TOO_LARGE")
            : base($"Export contains {rowCount} rows which exceeds the maximum limit of {maxRows} rows.")
        {
            ErrorCode = errorCode;
            RowCount = rowCount;
            MaxRows = maxRows;
        }
    }

    public interface IExcelExportService
    {
        Task<ExcelExportResult> BuildSupplierWorkbookAsync(
            int supplierId,
            ExportAudience audience,
            int? adminUserId = null,
            CancellationToken cancellationToken = default);

        Task<ExcelExportResult> BuildBulkWorkbookAsync(
            ReviewQueueQueryDto filter,
            int adminUserId,
            int? maxRowsOverride = null,
            CancellationToken cancellationToken = default);
    }
}
