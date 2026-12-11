namespace KYC_eInvoiceHub.Business.Services.Export
{
    /// <summary>
    /// Centralized defaults, sheet names, column widths, and fixed styling constants for Excel exports.
    /// Theme-free fixed colors used exclusively by the ClosedXML exporter.
    /// </summary>
    public static class ExcelExportDefaults
    {
        public const int ExportMaxRows = 5000;
        public const int DefaultExportRateLimitPerMinute = 10;
        public const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        public const string WorkbookAuthor = "SupplierKYC Connect";
        public const string WorkbookCompany = "Safari Hypermarket LLC";

        // Sheet names (PDF-layout workbook)
        public const string KycFormSheetName = "KYC Form";
        public const string SectionIAdminSheetName = "Section I (Admin)";
        public const string BulkSuppliersSheetName = "Suppliers";

        // Column widths matching Supplier_KYC_Form_PDF_Layout.xlsx
        public const double ColAWidth = 58;
        public const double ColBWidth = 72;

        // Typography
        public const string FontName = "Arial";
        public const double FontSize = 10;
        public const double TitleFontSize = 13;
        public const double SubtitleTitleFontSize = 11;
        public const double SubtitleNoteFontSize = 9;

        // Fixed colors (PDF layout)
        public const string NavyBarFillHex = "#1B365D";
        public const string LightBlueBarFillHex = "#D9E1F2";
        public const string LightBlueBarTextHex = "#1B365D";
        public const string TableHeaderFillHex = "#E8ECEF";
        public const string TableHeaderTextHex = "#1F2937";
        public const string RoleSubHeaderFillHex = "#EEF2F7";
        public const string RoleSubHeaderTextHex = "#1B365D";
        public const string WhiteHex = "#FFFFFF";
        public const string DarkTextHex = "#1F2937";
        public const string MutedTextHex = "#4B5563";
        public const string DraftBannerFillHex = "#FFF3CD";
        public const string DraftBannerTextHex = "#856404";
        public const string AdminRedFillHex = "#C62828";
        public const string AdminSoftRedFillHex = "#FFEBEE";
        public const string BorderHex = "#BFBFBF";
        public const string ZebraFillHex = "#F7F9FC";

        // Formats
        public const string DateFormat = "dd-MMM-yyyy";
        public const string AedCurrencyFormat = "\"AED\" #,##0";

        // Checkboxes
        public const string CheckedBox = "☒";
        public const string UncheckedBox = "☐";

        // Print header / footer
        public const string PrintHeaderText = "SAFARI HYPERMARKET LLC";
        public const string PrintFooterText = "Page &P of &N";
    }
}
