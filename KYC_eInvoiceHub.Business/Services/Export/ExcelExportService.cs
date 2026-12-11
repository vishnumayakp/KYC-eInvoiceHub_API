using System.Text.RegularExpressions;
using ClosedXML.Excel;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services.Admin;
using KYC_eInvoiceHub.Business.Validation;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KYC_eInvoiceHub.Business.Services.Export
{
    public class ExcelExportService : IExcelExportService
    {
        private readonly AppDbContext _context;
        private readonly IDocumentRequirementService _requirementService;
        private readonly ILogger<ExcelExportService> _logger;

        private static readonly Regex SafeFileCodeRegex = new(@"[^A-Za-z0-9_-]", RegexOptions.Compiled);

        public ExcelExportService(
            AppDbContext context,
            IDocumentRequirementService requirementService,
            ILogger<ExcelExportService> logger)
        {
            _context = context;
            _requirementService = requirementService;
            _logger = logger;
        }

        public static string SanitizeFileCode(string? supplierCode)
        {
            if (string.IsNullOrWhiteSpace(supplierCode))
                return "SUPPLIER";
            var cleaned = SafeFileCodeRegex.Replace(supplierCode.Trim(), "_");
            return string.IsNullOrWhiteSpace(cleaned) ? "SUPPLIER" : cleaned;
        }

        public static string FormatIbanGroupsOf4(string? iban)
        {
            if (string.IsNullOrWhiteSpace(iban))
                return string.Empty;
            var compact = Regex.Replace(iban.Trim().ToUpperInvariant(), @"\s+", "");
            if (compact.Length == 0)
                return string.Empty;

            var parts = new List<string>();
            for (int i = 0; i < compact.Length; i += 4)
            {
                parts.Add(compact.Substring(i, Math.Min(4, compact.Length - i)));
            }
            return string.Join(" ", parts);
        }

        /// <summary>
        /// Shared formula-injection-safe text writer used by every string cell in every sheet.
        /// Never uses SetFormulaA1. Neutralizes leading =, +, -, @, \t, \r.
        /// </summary>
        public static void SetSafeText(IXLCell cell, string? value)
        {
            cell.Style.NumberFormat.Format = "@";
            if (string.IsNullOrEmpty(value))
            {
                cell.Value = string.Empty;
                return;
            }

            var firstChar = value[0];
            if (firstChar is '=' or '+' or '-' or '@' or '\t' or '\r')
            {
                cell.Value = "'" + value;
                cell.Style.IncludeQuotePrefix = true;
            }
            else
            {
                cell.Value = value;
            }
        }

        private static void SetSafeDate(IXLCell cell, DateTime? value)
        {
            if (!value.HasValue || value.Value == default)
            {
                cell.Value = string.Empty;
                return;
            }
            cell.Value = value.Value.Date;
            cell.Style.DateFormat.Format = ExcelExportDefaults.DateFormat;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        }

        private static void SetSafeAedAmount(IXLCell cell, decimal? value)
        {
            if (!value.HasValue)
            {
                cell.Value = string.Empty;
                return;
            }
            cell.Value = value.Value;
            cell.Style.NumberFormat.Format = ExcelExportDefaults.AedCurrencyFormat;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        }

        public static string FormatYesNoCheckboxes(bool? value)
        {
            var yesBox = value == true ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox;
            var noBox = value == false ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox;
            return $"{yesBox} Yes   {noBox} No";
        }

        public static string FormatTriStateCheckboxes(TriStateOption? value)
        {
            var yesBox = value == TriStateOption.Yes ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox;
            var noBox = value == TriStateOption.No ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox;
            var naBox = value == TriStateOption.NA ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox;
            return $"{yesBox} Yes   {noBox} No   {naBox} N/A";
        }

        public static string FormatEnhancedCheckboxes(YesNoNaOption? value)
        {
            var yesBox = value == YesNoNaOption.Yes ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox;
            var noBox = value == YesNoNaOption.No ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox;
            var naBox = value == YesNoNaOption.NotApplicable ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox;
            var tbaBox = value == YesNoNaOption.ToBeAssessedByRecipient ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox;
            return $"{yesBox} Yes   {noBox} No   {naBox} Not Applicable   {tbaBox} To Be Assessed by Recipient";
        }

        private static bool IsSubmittedOrLater(OverallStatus status) =>
            status is OverallStatus.FormSubmitted
                or OverallStatus.UnderAdminReview
                or OverallStatus.AdditionalInformationRequired
                or OverallStatus.Approved
                or OverallStatus.Rejected;

        public async Task<ExcelExportResult> BuildSupplierWorkbookAsync(
            int supplierId,
            ExportAudience audience,
            int? adminUserId = null,
            CancellationToken cancellationToken = default)
        {
            // Load supplier and all required sections with AsNoTracking in a single split query (no N+1)
            var query = _context.Suppliers
                .AsNoTracking()
                .AsSplitQuery()
                .Include(s => s.HeaderInformation)
                .Include(s => s.LegalInformation)
                .Include(s => s.AddressInformation)
                .Include(s => s.EInvoiceInformation)
                .Include(s => s.Representatives)
                .Include(s => s.RiskInformation)
                .Include(s => s.BusinessProfile)
                .Include(s => s.BankInformation)
                .Include(s => s.EnhancedVerification)
                .Include(s => s.Documents)
                .Include(s => s.Declaration);

            Supplier? supplier;
            if (audience == ExportAudience.Admin)
            {
                supplier = await query
                    .Include(s => s.InternalVerification)
                    .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken);
            }
            else
            {
                // Supplier audience: never even load Section I, History, or Admin entities
                supplier = await query
                    .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken);
            }

            if (supplier == null)
            {
                throw new KeyNotFoundException("Supplier not found.");
            }

            if (audience == ExportAudience.Admin && !IsSubmittedOrLater(supplier.OverallStatus))
            {
                throw new ExportNotAvailableException(
                    "This form can only be exported by an admin after the supplier submits it.");
            }

            var reqMap = _requirementService.EvaluateRequirements(
                supplier,
                supplier.LegalInformation,
                supplier.BusinessProfile,
                supplier.EnhancedVerification,
                supplier.Representatives);

            var now = DateTime.UtcNow;

            using var wb = CreateBaseWorkbook();

            // Sheet 1: "KYC Form" (exact PDF-layout single sheet for both audiences)
            BuildKycFormSheet(wb, supplier, reqMap);

            // Sheet 2: "Section I (Admin)" — ADMIN AUDIENCE ONLY
            if (audience == ExportAudience.Admin)
            {
                BuildSectionIAdminSheet(wb, supplier.InternalVerification);

                // Audit admin export (admin ID only, no sensitive values)
                if (adminUserId.HasValue)
                {
                    _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
                    {
                        SupplierId = supplier.SupplierId,
                        Action = "ExcelExported",
                        PreviousStatus = supplier.OverallStatus.ToString(),
                        NewStatus = supplier.OverallStatus.ToString(),
                        PerformedByRole = "Admin",
                        PerformedByUserId = adminUserId.Value,
                        Remarks = null,
                        CreatedAt = now
                    });
                    await _context.SaveChangesAsync(cancellationToken);
                }

                _logger.LogInformation(
                    "Excel export completed. SupplierId={SupplierId}, Role=Admin, AdminUserId={AdminUserId}, ExportType=SingleSupplier",
                    supplierId, adminUserId ?? 0);
            }
            else
            {
                _logger.LogInformation(
                    "Excel export completed. SupplierId={SupplierId}, Role=Supplier, ExportType=SupplierSelf",
                    supplierId);
            }

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            var fileName = $"SupplierKYC_{SanitizeFileCode(supplier.SupplierCode)}_{now:yyyyMMdd}.xlsx";
            return new ExcelExportResult(ms.ToArray(), fileName);
        }

        public async Task<ExcelExportResult> BuildBulkWorkbookAsync(
            ReviewQueueQueryDto filter,
            int adminUserId,
            int? maxRowsOverride = null,
            CancellationToken cancellationToken = default)
        {
            var maxRows = maxRowsOverride ?? ExcelExportDefaults.ExportMaxRows;
            var reviewStatuses = new[]
            {
                OverallStatus.FormSubmitted,
                OverallStatus.UnderAdminReview,
                OverallStatus.AdditionalInformationRequired,
                OverallStatus.Approved,
                OverallStatus.Rejected
            };

            var q = _context.Suppliers
                .AsNoTracking()
                .AsSplitQuery()
                .Include(s => s.HeaderInformation)
                .Include(s => s.LegalInformation)
                .Include(s => s.AddressInformation)
                .Include(s => s.EInvoiceInformation)
                .Include(s => s.Representatives)
                .Include(s => s.RiskInformation)
                .Include(s => s.BusinessProfile)
                .Include(s => s.BankInformation)
                .Include(s => s.EnhancedVerification)
                .Include(s => s.Documents)
                .Include(s => s.InternalVerification)
                    .ThenInclude(iv => iv!.UpdatedByAdmin)
                .Include(s => s.SubmissionHistory)
                .Where(s => reviewStatuses.Contains(s.OverallStatus));

            if (!string.IsNullOrWhiteSpace(filter.Status) &&
                Enum.TryParse<OverallStatus>(filter.Status, ignoreCase: true, out var parsedStatus))
            {
                q = q.Where(s => s.OverallStatus == parsedStatus);
            }

            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var term = filter.Search.Trim().ToLowerInvariant();
                q = q.Where(s =>
                    s.SupplierCode.ToLower().Contains(term) ||
                    s.Username.ToLower().Contains(term) ||
                    (s.HeaderInformation != null && s.HeaderInformation.SupplierName != null && s.HeaderInformation.SupplierName.ToLower().Contains(term)) ||
                    (s.LegalInformation != null && s.LegalInformation.LegalName.ToLower().Contains(term)));
            }

            if (filter.SubmittedFrom.HasValue)
                q = q.Where(s => s.SubmittedAt.HasValue && s.SubmittedAt.Value >= filter.SubmittedFrom.Value);

            if (filter.SubmittedTo.HasValue)
                q = q.Where(s => s.SubmittedAt.HasValue && s.SubmittedAt.Value <= filter.SubmittedTo.Value);

            var totalMatching = await q.CountAsync(cancellationToken);
            if (totalMatching > maxRows)
            {
                throw new ExportTooLargeException(totalMatching, maxRows);
            }

            var matching = await q.ToListAsync(cancellationToken);
            var now = DateTime.UtcNow;

            var sortBy = filter.SortBy?.Trim().ToLowerInvariant();
            var desc = string.Equals(filter.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);

            IEnumerable<Supplier> ordered = sortBy switch
            {
                "submittedat" => desc
                    ? matching.OrderByDescending(s => s.SubmittedAt ?? DateTime.MinValue)
                    : matching.OrderBy(s => s.SubmittedAt ?? DateTime.MaxValue),
                "suppliercode" => desc
                    ? matching.OrderByDescending(s => s.SupplierCode, StringComparer.OrdinalIgnoreCase)
                    : matching.OrderBy(s => s.SupplierCode, StringComparer.OrdinalIgnoreCase),
                "status" => desc
                    ? matching.OrderByDescending(s => s.OverallStatus.ToString(), StringComparer.OrdinalIgnoreCase)
                    : matching.OrderBy(s => s.OverallStatus.ToString(), StringComparer.OrdinalIgnoreCase),
                _ => matching
                    .OrderBy(s => s.OverallStatus == OverallStatus.FormSubmitted ? 0 : 1)
                    .ThenBy(s => s.SubmittedAt ?? DateTime.MaxValue)
            };

            using var wb = CreateBaseWorkbook();
            var ws = wb.Worksheets.Add(ExcelExportDefaults.BulkSuppliersSheetName);

            var headers = new[]
            {
                "Supplier ID", "Legal Name", "Trading Name", "TRN", "Licence Number", "Licence Expiry",
                "Country", "City", "Bank Country", "Annual Transaction Value", "Status",
                "Submission Reference", "Submitted At", "Days Waiting", "Risk Flag Count", "Last Reviewed By"
            };

            for (int c = 0; c < headers.Length; c++)
            {
                ws.Cell(1, c + 1).Value = headers[c];
            }
            StyleBulkHeaderRow(ws, 1, headers.Length);

            int row = 2;
            foreach (var s in ordered)
            {
                var reqs = _requirementService.EvaluateRequirements(
                    s, s.LegalInformation, s.BusinessProfile, s.EnhancedVerification, s.Representatives);
                var resubCount = s.SubmissionHistory.Count(h => h.Action == "FormResubmitted");
                var flags = RiskFlagService.Evaluate(
                    s.LegalInformation, s.EInvoiceInformation, s.RiskInformation,
                    s.BusinessProfile, s.BankInformation, s.EnhancedVerification,
                    s.Documents.ToList(), reqs, resubCount, now);

                var latestRef = s.SubmissionHistory
                    .Where(h => h.Action is "FormSubmitted" or "FormResubmitted")
                    .OrderByDescending(h => h.CreatedAt)
                    .ThenByDescending(h => h.Id)
                    .Select(h => h.Remarks)
                    .FirstOrDefault();

                int daysWaiting = s.SubmittedAt.HasValue
                    ? Math.Max(0, (int)Math.Floor((now - s.SubmittedAt.Value).TotalDays))
                    : 0;

                var lastReviewedBy = s.InternalVerification?.UpdatedByAdmin?.Username
                    ?? s.InternalVerification?.ReviewedBy
                    ?? string.Empty;

                SetSafeText(ws.Cell(row, 1), s.SupplierCode);
                SetSafeText(ws.Cell(row, 2), s.LegalInformation?.LegalName ?? s.HeaderInformation?.SupplierName ?? s.Username);
                SetSafeText(ws.Cell(row, 3), s.LegalInformation?.TradingName);
                SetSafeText(ws.Cell(row, 4), s.LegalInformation?.VatRegistrationNumber ?? s.EInvoiceInformation?.SellerTaxIdentifierTrn);
                SetSafeText(ws.Cell(row, 5), s.LegalInformation?.TradeLicenceNumber);
                SetSafeDate(ws.Cell(row, 6), s.LegalInformation?.LicenceExpiryDate);
                SetSafeText(ws.Cell(row, 7), s.AddressInformation?.Country ?? s.LegalInformation?.CountryOfIncorporation);
                SetSafeText(ws.Cell(row, 8), s.AddressInformation?.City);
                SetSafeText(ws.Cell(row, 9), s.BankInformation?.BankCountry);
                SetSafeAedAmount(ws.Cell(row, 10), s.BusinessProfile?.ExpectedAnnualTransactionValue);
                SetSafeText(ws.Cell(row, 11), s.OverallStatus.ToString());
                SetSafeText(ws.Cell(row, 12), latestRef);
                SetSafeDate(ws.Cell(row, 13), s.SubmittedAt);
                ws.Cell(row, 14).Value = daysWaiting;
                ws.Cell(row, 15).Value = RiskFlagService.CountHighAndMedium(flags);
                SetSafeText(ws.Cell(row, 16), lastReviewedBy);

                StyleBulkDataRow(ws, row, headers.Length);
                row++;
            }

            var widths = new double[] { 16, 30, 24, 20, 20, 15, 18, 16, 18, 22, 24, 26, 15, 14, 15, 20 };
            for (int c = 0; c < widths.Length; c++)
                ws.Column(c + 1).Width = widths[c];

            ws.Range(1, 1, Math.Max(1, row - 1), headers.Length).SetAutoFilter();
            ws.SheetView.FreezeRows(1);
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.FitToPages(1, 0);

            _logger.LogInformation(
                "Excel export completed. Role=Admin, AdminUserId={AdminUserId}, ExportType=Bulk, RowCount={RowCount}",
                adminUserId, matching.Count);

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            var fileName = $"SupplierKYC_Bulk_{now:yyyyMMdd}.xlsx";
            return new ExcelExportResult(ms.ToArray(), fileName);
        }

        // ── Workbook & Sheet Styling Helpers ──────────────────────────────────

        private static XLWorkbook CreateBaseWorkbook()
        {
            var wb = new XLWorkbook();
            wb.Properties.Author = ExcelExportDefaults.WorkbookAuthor;
            wb.Properties.Company = ExcelExportDefaults.WorkbookCompany;
            wb.Properties.Title = "Supplier KYC & UAE e-Invoicing Data Collection Template";
            wb.Style.Font.FontName = ExcelExportDefaults.FontName;
            wb.Style.Font.FontSize = ExcelExportDefaults.FontSize;
            wb.Style.Font.FontColor = XLColor.FromHtml(ExcelExportDefaults.DarkTextHex);
            return wb;
        }

        private static IXLWorksheet InitPdfLayoutSheet(XLWorkbook wb, string sheetName)
        {
            var ws = wb.Worksheets.Add(sheetName);
            ws.ShowGridLines = false;
            ws.Column(1).Width = ExcelExportDefaults.ColAWidth;
            ws.Column(2).Width = ExcelExportDefaults.ColBWidth;
            return ws;
        }

        private static void ConfigurePdfPrintSetup(IXLWorksheet ws, int titleBlockEndRow)
        {
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.PageOrientation = XLPageOrientation.Portrait;
            ws.PageSetup.FitToPages(1, 0);
            ws.PageSetup.SetRowsToRepeatAtTop(1, titleBlockEndRow);
            ws.PageSetup.Header.Center.AddText(ExcelExportDefaults.PrintHeaderText);
            ws.PageSetup.Footer.Right.AddText(ExcelExportDefaults.PrintFooterText);
            ws.PageSetup.Margins.Top = 0.6;
            ws.PageSetup.Margins.Bottom = 0.6;
            ws.PageSetup.Margins.Left = 0.4;
            ws.PageSetup.Margins.Right = 0.4;
        }

        private static double ComputeRowHeight(string? colAText, string? colBText, bool merged = false, double minHeight = 20)
        {
            static int EstimateLines(string? text, int charsPerLine)
            {
                if (string.IsNullOrEmpty(text)) return 1;
                int total = 0;
                foreach (var segment in text.Replace("\r\n", "\n").Split('\n'))
                {
                    total += Math.Max(1, (int)Math.Ceiling((double)segment.Length / charsPerLine));
                }
                return Math.Max(1, total);
            }

            int lines = merged
                ? EstimateLines(colAText, 114)
                : Math.Max(EstimateLines(colAText, 50), EstimateLines(colBText, 64));

            return Math.Max(minHeight, lines * 14.5 + 6.0);
        }

        private static int AddMergedBanner(
            IXLWorksheet ws,
            int row,
            string text,
            string fillHex,
            string textHex,
            double fontSize = ExcelExportDefaults.FontSize,
            bool bold = true,
            bool italic = false,
            XLAlignmentHorizontalValues align = XLAlignmentHorizontalValues.Left,
            double minHeight = 22)
        {
            var range = ws.Range(row, 1, row, 2);
            range.Merge();
            SetSafeText(ws.Cell(row, 1), text);
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(fillHex);
            range.Style.Font.FontName = ExcelExportDefaults.FontName;
            range.Style.Font.FontSize = fontSize;
            range.Style.Font.Bold = bold;
            range.Style.Font.Italic = italic;
            range.Style.Font.FontColor = XLColor.FromHtml(textHex);
            range.Style.Alignment.Horizontal = align;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            range.Style.Alignment.WrapText = true;
            range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.OutsideBorderColor = XLColor.FromHtml(ExcelExportDefaults.BorderHex);
            ws.Row(row).Height = ComputeRowHeight(text, null, merged: true, minHeight: minHeight);
            return row + 1;
        }

        private static int AddSectionBar(IXLWorksheet ws, int row, string title) =>
            AddMergedBanner(
                ws,
                row,
                title,
                ExcelExportDefaults.NavyBarFillHex,
                ExcelExportDefaults.WhiteHex,
                fontSize: 10.5,
                bold: true,
                align: XLAlignmentHorizontalValues.Left,
                minHeight: 24);

        private static int AddSubSectionBar(IXLWorksheet ws, int row, string title) =>
            AddMergedBanner(
                ws,
                row,
                title,
                ExcelExportDefaults.LightBlueBarFillHex,
                ExcelExportDefaults.LightBlueBarTextHex,
                fontSize: 10,
                bold: true,
                align: XLAlignmentHorizontalValues.Left,
                minHeight: 22);

        private static int AddRoleHeadingRow(IXLWorksheet ws, int row, string roleHeading) =>
            AddMergedBanner(
                ws,
                row,
                roleHeading,
                ExcelExportDefaults.RoleSubHeaderFillHex,
                ExcelExportDefaults.RoleSubHeaderTextHex,
                fontSize: 10,
                bold: true,
                align: XLAlignmentHorizontalValues.Left,
                minHeight: 21);

        private static int AddTableHeaderRow(IXLWorksheet ws, int row, string leftHeader, string rightHeader)
        {
            SetSafeText(ws.Cell(row, 1), leftHeader);
            SetSafeText(ws.Cell(row, 2), rightHeader);
            var range = ws.Range(row, 1, row, 2);
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(ExcelExportDefaults.TableHeaderFillHex);
            range.Style.Font.FontName = ExcelExportDefaults.FontName;
            range.Style.Font.FontSize = ExcelExportDefaults.FontSize;
            range.Style.Font.Bold = true;
            range.Style.Font.FontColor = XLColor.FromHtml(ExcelExportDefaults.TableHeaderTextHex);
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            range.Style.Alignment.WrapText = true;
            ApplyTableBorders(range);
            ws.Row(row).Height = 21;
            return row + 1;
        }

        private static void ApplyTableBorders(IXLRange range)
        {
            var borderColor = XLColor.FromHtml(ExcelExportDefaults.BorderHex);
            range.Style.Border.TopBorder = XLBorderStyleValues.Thin;
            range.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            range.Style.Border.LeftBorder = XLBorderStyleValues.Thin;
            range.Style.Border.RightBorder = XLBorderStyleValues.Thin;
            range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.TopBorderColor = borderColor;
            range.Style.Border.BottomBorderColor = borderColor;
            range.Style.Border.LeftBorderColor = borderColor;
            range.Style.Border.RightBorderColor = borderColor;
            range.Style.Border.InsideBorderColor = borderColor;
        }

        private static void StyleTwoColDataRow(IXLWorksheet ws, int row, string? colAText, string? colBText)
        {
            var range = ws.Range(row, 1, row, 2);
            range.Style.Font.FontName = ExcelExportDefaults.FontName;
            range.Style.Font.FontSize = ExcelExportDefaults.FontSize;
            range.Style.Font.FontColor = XLColor.FromHtml(ExcelExportDefaults.DarkTextHex);
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            range.Style.Alignment.WrapText = true;
            ApplyTableBorders(range);
            ws.Row(row).Height = ComputeRowHeight(colAText, colBText);
        }

        private static int AddTextRow(IXLWorksheet ws, int row, string label, string? value)
        {
            SetSafeText(ws.Cell(row, 1), label);
            SetSafeText(ws.Cell(row, 2), value);
            StyleTwoColDataRow(ws, row, label, value);
            return row + 1;
        }

        private static int AddDateRow(IXLWorksheet ws, int row, string label, DateTime? value)
        {
            SetSafeText(ws.Cell(row, 1), label);
            SetSafeDate(ws.Cell(row, 2), value);
            StyleTwoColDataRow(ws, row, label, value?.ToString(ExcelExportDefaults.DateFormat));
            // Keep date format & left alignment after StyleTwoColDataRow
            if (value.HasValue && value.Value != default)
            {
                ws.Cell(row, 2).Style.DateFormat.Format = ExcelExportDefaults.DateFormat;
                ws.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            }
            return row + 1;
        }

        private static int AddAedRow(IXLWorksheet ws, int row, string label, decimal? value)
        {
            SetSafeText(ws.Cell(row, 1), label);
            SetSafeAedAmount(ws.Cell(row, 2), value);
            StyleTwoColDataRow(ws, row, label, value.HasValue ? $"AED {value.Value:N0}" : string.Empty);
            if (value.HasValue)
            {
                ws.Cell(row, 2).Style.NumberFormat.Format = ExcelExportDefaults.AedCurrencyFormat;
                ws.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            }
            return row + 1;
        }

        private static int AddSpacerRow(IXLWorksheet ws, int row)
        {
            ws.Row(row).Height = 8;
            return row + 1;
        }

        // ── Sheet 1: "KYC Form" (Single-Sheet PDF Layout) ─────────────────────

        private static void BuildKycFormSheet(
            XLWorkbook wb,
            Supplier supplier,
            Dictionary<string, bool> reqMap)
        {
            var ws = InitPdfLayoutSheet(wb, ExcelExportDefaults.KycFormSheetName);
            int r = 1;

            // Title Block
            r = AddMergedBanner(
                ws, r,
                "SAFARI HYPERMARKET LLC",
                ExcelExportDefaults.NavyBarFillHex,
                ExcelExportDefaults.WhiteHex,
                fontSize: ExcelExportDefaults.TitleFontSize,
                bold: true,
                align: XLAlignmentHorizontalValues.Center,
                minHeight: 26);

            r = AddMergedBanner(
                ws, r,
                "SUPPLIER KYC & UAE e-INVOICING DATA COLLECTION TEMPLATE",
                ExcelExportDefaults.NavyBarFillHex,
                ExcelExportDefaults.WhiteHex,
                fontSize: ExcelExportDefaults.SubtitleTitleFontSize,
                bold: true,
                align: XLAlignmentHorizontalValues.Center,
                minHeight: 24);

            r = AddMergedBanner(
                ws, r,
                "Supplier Verification | VAT Compliance Support | e-Invoicing Readiness | Onboarding & Periodic Review",
                ExcelExportDefaults.LightBlueBarFillHex,
                ExcelExportDefaults.LightBlueBarTextHex,
                fontSize: ExcelExportDefaults.SubtitleNoteFontSize,
                bold: false,
                italic: true,
                align: XLAlignmentHorizontalValues.Center,
                minHeight: 20);

            bool isDraft = !IsSubmittedOrLater(supplier.OverallStatus);
            if (isDraft)
            {
                r = AddMergedBanner(
                    ws, r,
                    "DRAFT - not submitted",
                    ExcelExportDefaults.DraftBannerFillHex,
                    ExcelExportDefaults.DraftBannerTextHex,
                    fontSize: 10,
                    bold: true,
                    align: XLAlignmentHorizontalValues.Center,
                    minHeight: 22);
            }

            int titleBlockEndRow = r - 1;
            r = AddSpacerRow(ws, r);

            // Header Table
            var h = supplier.HeaderInformation;
            r = AddTableHeaderRow(ws, r, "Field / requirement", "Supplier response");
            r = AddTextRow(ws, r, "Supplier name", h?.SupplierName ?? supplier.LegalInformation?.LegalName ?? supplier.Username);
            r = AddDateRow(ws, r, "Date submitted", h?.DateSubmitted ?? supplier.SubmittedAt);
            r = AddTextRow(ws, r, "Recipient / customer", string.IsNullOrWhiteSpace(h?.RecipientCustomer) ? ExcelExportDefaults.WorkbookCompany : h!.RecipientCustomer);
            r = AddTextRow(ws, r, "Supplier reference / vendor code (if known)", string.IsNullOrWhiteSpace(h?.SupplierReferenceCode) ? supplier.SupplierCode : h!.SupplierReferenceCode);
            r = AddSpacerRow(ws, r);

            // SECTION A
            r = AddSectionBar(ws, r, "SECTION A - SUPPLIER MASTER & E-INVOICING INFORMATION");

            // A1
            var a1 = supplier.LegalInformation;
            r = AddSubSectionBar(ws, r, "A1. Supplier Legal Information");
            r = AddTableHeaderRow(ws, r, "Field / requirement", "Supplier response");
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.LegalName", "Legal Name"), a1?.LegalName);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.TradingName", "Trading Name"), a1?.TradingName);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.LegalForm", "Legal Form"), a1?.LegalForm);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.CountryOfIncorporation", "Country of Incorporation"), a1?.CountryOfIncorporation);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.TradeLicenceNumber", "Trade / Commercial Licence Number"), a1?.TradeLicenceNumber);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.LicenceIssuingAuthority", "Licence Issuing Authority"), a1?.LicenceIssuingAuthority);
            r = AddDateRow(ws, r, SectionFieldMetadata.FormatLabel("A1.LicenceIssueDate", "Licence Issue Date"), a1?.LicenceIssueDate);
            r = AddDateRow(ws, r, SectionFieldMetadata.FormatLabel("A1.LicenceExpiryDate", "Licence Expiry Date"), a1?.LicenceExpiryDate);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.CertificateOfIncorporationNumber", "Certificate of Incorporation Number, where applicable"), a1?.CertificateOfIncorporationNumber);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.CorporateTaxNumber", "Corporate Tax Registration / Tax Identification Number"), a1?.CorporateTaxNumber);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.VatRegistrationNumber", "VAT Registration Number / TRN, where applicable"), a1?.VatRegistrationNumber);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.Website", "Website"), a1?.Website);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.MainTelephoneNumber", "Main Telephone Number"), a1?.MainTelephoneNumber);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A1.GeneralEmailAddress", "General Email Address"), a1?.GeneralEmailAddress);
            r = AddSpacerRow(ws, r);

            // A2
            var a2 = supplier.AddressInformation;
            var actualPlace = !string.IsNullOrWhiteSpace(a2?.ActualPlaceOfBusiness)
                ? a2!.ActualPlaceOfBusiness
                : (a2?.IsActualSameAsRegistered == true ? a2.RegisteredAddress : null);
            r = AddSubSectionBar(ws, r, "A2. Registered and Business Address");
            r = AddTableHeaderRow(ws, r, "Field / requirement", "Supplier response");
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A2.RegisteredAddress", "Registered Address"), a2?.RegisteredAddress);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A2.ActualPlaceOfBusiness", "Actual Place of Business"), actualPlace);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A2.AddressLine1", "Address Line 1"), a2?.AddressLine1);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A2.AddressLine2", "Address Line 2"), a2?.AddressLine2);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A2.City", "City"), a2?.City);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A2.EmirateStateProvince", "Emirate / State / Province"), a2?.EmirateStateProvince);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A2.Country", "Country"), a2?.Country);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A2.PostalCode", "Postal Code, where applicable"), a2?.PostalCode);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A2.PoBox", "PO Box, where applicable"), a2?.POBox);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A2.IsActualSameAsRegistered", "Is the actual place of business the same as the registered address?"), FormatYesNoCheckboxes(a2?.IsActualSameAsRegistered));
            r = AddSpacerRow(ws, r);

            // A3
            var a3 = supplier.EInvoiceInformation;
            r = AddSubSectionBar(ws, r, "A3. UAE e-Invoicing Information");
            r = AddTableHeaderRow(ws, r, "Field / requirement", "Supplier response");
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.SupplierLegalNameForEInvoicing", "Supplier Legal Name for e-Invoicing"), a3?.SupplierLegalNameForEInvoicing);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.SellerTaxIdentifierTrn", "Seller Tax Identifier / TRN"), a3?.SellerTaxIdentifierTrn);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.SellerElectronicAddress", "Seller Electronic Address"), a3?.SellerElectronicAddress);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.ElectronicAddressSchemeId", "Electronic Address Scheme Identifier"), a3?.ElectronicAddressSchemeId);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.LegalRegistrationIdentifier", "Legal Registration Identifier"), a3?.LegalRegistrationIdentifier);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.LegalRegistrationIdentifierType", "Legal Registration Identifier Type"), a3?.LegalRegistrationIdentifierType);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.CountryCode", "Country Code"), a3?.CountryCode);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.EmirateSubdivisionCode", "Emirate / Country Subdivision Code"), a3?.EmirateSubdivisionCode);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.PreferredEInvoicingContactEmail", "Preferred e-Invoicing Contact Email"), a3?.PreferredEInvoicingContactEmail);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.ErpAccountingSystemUsed", "ERP / Accounting System Used"), a3?.ErpAccountingSystemUsed);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.EInvoicingServiceProvider", "e-Invoicing Service Provider / Accredited Service Provider, if appointed"), a3?.EInvoicingServiceProvider);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("A3.PeppolIdEndpointDetails", "Peppol ID / electronic invoicing endpoint details, where available"), a3?.PeppolIdEndpointDetails);
            r = AddSpacerRow(ws, r);

            // SECTION B
            r = AddSectionBar(ws, r, "SECTION B - AUTHORISED REPRESENTATIVE INFORMATION");
            r = AddTableHeaderRow(ws, r, "Field / requirement", "Supplier response");
            var repsByRole = supplier.Representatives
                .GroupBy(x => x.RoleType)
                .ToDictionary(g => g.Key, g => g.First());

            var fullRoles = new (RepresentativeRole Role, string Heading)[]
            {
                (RepresentativeRole.CompanyHeadCeo, "AUTHORIZED COMPANY HEAD / CEO OF THE COMPANY (MANDATORY)"),
                (RepresentativeRole.SalesManager, "SALES MANAGER (MANDATORY)"),
                (RepresentativeRole.SalesSupervisor, "SALES SUPERVISOR [MANDATORY]"),
                (RepresentativeRole.SalesMan, "SALES MAN [MANDATORY]")
            };

            foreach (var (role, heading) in fullRoles)
            {
                repsByRole.TryGetValue(role, out var rep);
                r = AddRoleHeadingRow(ws, r, heading);
                r = AddTextRow(ws, r, "NAME:", rep?.Name);
                r = AddTextRow(ws, r, "EMAIL:", rep?.Email);
                r = AddTextRow(ws, r, "PHONE:", rep?.Phone);
            }

            repsByRole.TryGetValue(RepresentativeRole.PoPurchase, out var poRep);
            repsByRole.TryGetValue(RepresentativeRole.AccountsDepartment, out var accRep);
            r = AddTextRow(ws, r, "PO & PURCHASE EMAIL", poRep?.Email);
            r = AddTextRow(ws, r, "ACCOUNTS DEPARTMENT EMAIL", accRep?.Email);
            r = AddSpacerRow(ws, r);

            // SECTION C
            var c = supplier.RiskInformation;
            r = AddSectionBar(ws, r, "SECTION C - BUSINESS PREMISES & RISK INFORMATION");
            r = AddTableHeaderRow(ws, r, "Requirement / Question", "Response / Details");
            r = AddRiskQuestionRow(ws, r, "Supplier has an actual place of business compatible with its activities.", c?.IsActualPlaceCompatible, c?.ActualPlaceCompatibleDetails);
            r = AddRiskQuestionRow(ws, r, "Address / premises can be verified electronically or by field visit.", c?.CanBeVerified, c?.CanBeVerifiedDetails);
            r = AddRiskQuestionRow(ws, r, "Supplier has changed its address more than twice in the previous 12 months.", c?.ChangedAddressMoreThanTwice, c?.ChangedAddressDetails);
            r = AddRiskQuestionRow(ws, r, "Supplier has changed key employees or key contact persons more than twice in the previous 12 months.", c?.ChangedKeyEmployeesMoreThanTwice, c?.ChangedKeyEmployeesDetails);
            r = AddRiskQuestionRow(ws, r, "Supplier has undertaken transactions disproportionate or unexpected in volume, value, or nature compared with its business size or history.", c?.DisproportionateTransactions, c?.DisproportionateTransactionsDetails);
            r = AddSubSectionBar(ws, r, "Explanation of Risk Indicators");
            r = AddTableHeaderRow(ws, r, "Field / requirement", "Supplier response");
            r = AddTextRow(ws, r, "Commercial explanation / supporting details", c?.CommercialExplanation);
            r = AddSpacerRow(ws, r);

            // SECTION D
            var d = supplier.BusinessProfile;
            r = AddSectionBar(ws, r, "SECTION D - BUSINESS & TRANSACTION PROFILE");
            r = AddTableHeaderRow(ws, r, "Field / requirement", "Supplier response");
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("D.NatureOfBusiness", "Nature of Business"), d?.NatureOfBusiness);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("D.MainProductsServices", "Main Products / Services"), d?.MainProductsServices);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("D.MainBusinessActivities", "Main Business Activities"), d?.MainBusinessActivities);
            r = AddAedRow(ws, r, SectionFieldMetadata.FormatLabel("D.ExpectedAnnualTransactionValue", "Expected Annual Transaction Value with Customer"), d?.ExpectedAnnualTransactionValue);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("D.ExpectedTransactionFrequency", "Expected Transaction Frequency"), d?.ExpectedTransactionFrequency);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("D.CurrencyNormallyUsed", "Currency Normally Used"), d?.CurrencyNormallyUsed);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("D.MainCountriesOfOperation", "Main Countries of Operation"), d?.MainCountriesOfOperation);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("D.ActsAsIntermediary", "Whether Supplier Acts as an Intermediary"), FormatYesNoCheckboxes(d?.ActsAsIntermediary));
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("D.IntermediaryCommercialReason", "If intermediary: commercial reason"), d?.IntermediaryCommercialReason);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("D.UsesThirdPartyPaymentAccounts", "Whether Supplier Uses Third-Party Payment Accounts"), FormatYesNoCheckboxes(d?.UsesThirdPartyPaymentAccounts));
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("D.ThirdPartyPaymentExplanation", "If third-party payment account: explanation and supporting documentation"), d?.ThirdPartyPaymentExplanation);
            r = AddSpacerRow(ws, r);

            // SECTION E
            var e = supplier.BankInformation;
            r = AddSectionBar(ws, r, "SECTION E - BANK INFORMATION");
            r = AddTableHeaderRow(ws, r, "Field / requirement", "Supplier response");
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("E.BankName", "Bank Name"), e?.BankName);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("E.BankCountry", "Bank Country"), e?.BankCountry);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("E.AccountHolderName", "Account Holder Name"), e?.AccountHolderName);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("E.Iban", "IBAN"), FormatIbanGroupsOf4(e?.IBAN));
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("E.AccountNumber", "Account Number, where applicable"), e?.AccountNumber);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("E.SwiftBic", "SWIFT / BIC"), e?.SwiftBic);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("E.Currency", "Currency"), e?.Currency);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("E.BelongsToSupplierForBusiness", "The bank account belongs to the supplier and is used for business transactions."), FormatYesNoCheckboxes(e?.BelongsToSupplierForBusiness));
            r = AddSpacerRow(ws, r);

            // SECTION F
            var f = supplier.EnhancedVerification;
            r = AddSectionBar(ws, r, "SECTION F - ENHANCED VERIFICATION INFORMATION");
            r = AddTableHeaderRow(ws, r, "Enhanced verification item", "Response");
            r = AddTextRow(ws, r, "AED 375,000 threshold met / expected to be met", FormatEnhancedCheckboxes(f?.Threshold375kMet));
            r = AddTextRow(ws, r, "Written confirmation from an authorised UAE bank attached", FormatEnhancedCheckboxes(f?.UaeBankConfirmationAttached));
            r = AddTextRow(ws, r, "Public website / business profile available", FormatEnhancedCheckboxes(f?.PublicWebsiteAvailable));
            r = AddTextRow(ws, r, "Client / customer references or recommendations available, where applicable", FormatEnhancedCheckboxes(f?.ClientReferencesAvailable));
            r = AddTextRow(ws, r, "Public or business information reviewed", FormatEnhancedCheckboxes(f?.PublicInfoReviewed));
            r = AddTextRow(ws, r, "Any adverse information identified", FormatEnhancedCheckboxes(f?.AdverseInfoIdentified));
            r = AddSpacerRow(ws, r);

            // SECTION G (Metadata only: ticked checkbox + document name | Requirement status; NO file name, NO storage path, NO bytes)
            r = AddSectionBar(ws, r, "SECTION G - DOCUMENTS TO BE ATTACHED");
            r = AddTableHeaderRow(ws, r, "Document checklist", "Requirement status");
            var uploadedByCode = supplier.Documents
                .GroupBy(doc => doc.DocumentTypeCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UploadedAt).First(), StringComparer.OrdinalIgnoreCase);

            foreach (var item in DocumentCatalog.Items)
            {
                uploadedByCode.TryGetValue(item.Code, out var doc);
                bool isAttached = doc != null && !string.IsNullOrWhiteSpace(doc.FileName);
                bool isRequired = item.DefaultRequirement == RequirementStatus.Required
                    || (reqMap.TryGetValue(item.Code, out var dynamicReq) && dynamicReq && item.DefaultRequirement == RequirementStatus.Required);

                var docLabel = $"{(isAttached ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox)} {item.Title}";
                var reqStatus = isRequired
                    ? "Required"
                    : "Conditional - provide only where applicable";

                r = AddTextRow(ws, r, docLabel, reqStatus);
            }
            r = AddSpacerRow(ws, r);

            // SECTION H
            var decl = supplier.Declaration;
            r = AddSectionBar(ws, r, "SECTION H - SUPPLIER DECLARATION & CONSENT");
            r = AddDeclarationStatementRow(ws, r, decl?.ConfirmTrueAccurate == true,
                "We confirm that the information and documents provided in this form are true, accurate, complete, and current to the best of our knowledge.");
            r = AddDeclarationStatementRow(ws, r, decl?.UndertakeNotifyChanges == true,
                "We undertake to notify the recipient of any material change to our legal status, tax registration, business address, authorised representatives, banking details, or other information provided in this form.");
            r = AddDeclarationStatementRow(ws, r, decl?.UnderstandComplianceUse == true,
                "We understand that the information may be used for supplier onboarding, VAT compliance, supplier verification, e-Invoicing readiness, internal controls, and regulatory compliance.");

            r = AddTableHeaderRow(ws, r, "Field / requirement", "Supplier response");
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("H.AuthorisedSignatoryName", "Authorised Signatory Name"), decl?.AuthorisedSignatoryName);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("H.Designation", "Designation"), decl?.Designation);
            r = AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("H.Signature", "Signature"), !string.IsNullOrWhiteSpace(decl?.SignatureFilePath) ? "Uploaded" : "Not uploaded");
            r = AddDateRow(ws, r, SectionFieldMetadata.FormatLabel("H.DeclarationDate", "Date"), decl?.DeclarationDate);
            AddTextRow(ws, r, SectionFieldMetadata.FormatLabel("H.CompanyStamp", "Company Stamp"), !string.IsNullOrWhiteSpace(decl?.CompanyStampFilePath) ? "Uploaded" : "Not uploaded");

            ConfigurePdfPrintSetup(ws, titleBlockEndRow);
        }

        private static int AddRiskQuestionRow(IXLWorksheet ws, int row, string question, bool? answer, string? details)
        {
            var responseText = $"{FormatYesNoCheckboxes(answer)}\nDetails: {details ?? string.Empty}";
            return AddTextRow(ws, row, question, responseText);
        }

        private static int AddDeclarationStatementRow(IXLWorksheet ws, int row, bool accepted, string statement)
        {
            var text = $"{(accepted ? ExcelExportDefaults.CheckedBox : ExcelExportDefaults.UncheckedBox)} {statement}";
            return AddMergedBanner(
                ws,
                row,
                text,
                ExcelExportDefaults.WhiteHex,
                ExcelExportDefaults.DarkTextHex,
                fontSize: ExcelExportDefaults.FontSize,
                bold: false,
                align: XLAlignmentHorizontalValues.Left,
                minHeight: 24);
        }

        // ── Sheet 2: "Section I (Admin)" (Admin Audience Only) ────────────────

        private static void BuildSectionIAdminSheet(XLWorkbook wb, SupplierInternalVerification? iv)
        {
            var ws = InitPdfLayoutSheet(wb, ExcelExportDefaults.SectionIAdminSheetName);
            ws.SetTabColor(XLColor.FromHtml(ExcelExportDefaults.AdminRedFillHex));

            int r = 1;
            r = AddMergedBanner(
                ws, r,
                "SECTION I - INTERNAL USE BY RECIPIENT",
                ExcelExportDefaults.AdminRedFillHex,
                ExcelExportDefaults.WhiteHex,
                fontSize: ExcelExportDefaults.SubtitleTitleFontSize,
                bold: true,
                align: XLAlignmentHorizontalValues.Center,
                minHeight: 25);

            r = AddMergedBanner(
                ws, r,
                "FOR INTERNAL USE ONLY",
                ExcelExportDefaults.AdminSoftRedFillHex,
                ExcelExportDefaults.AdminRedFillHex,
                fontSize: 10,
                bold: true,
                align: XLAlignmentHorizontalValues.Center,
                minHeight: 21);

            int titleBlockEndRow = r - 1;
            r = AddSpacerRow(ws, r);

            r = AddTableHeaderRow(ws, r, "Field / requirement", "Verification response");
            r = AddTextRow(ws, r, "Supplier Category", iv?.SupplierCategory);
            r = AddTextRow(ws, r, "Standard Verification Completed", FormatYesNoCheckboxes(iv?.StandardVerificationCompleted));
            r = AddTextRow(ws, r, "Enhanced Verification Required", FormatYesNoCheckboxes(iv?.EnhancedVerificationRequired));
            r = AddTextRow(ws, r, "Trade Licence Verified", FormatYesNoCheckboxes(iv?.TradeLicenceVerified));
            r = AddTextRow(ws, r, "TRN Verified", FormatTriStateCheckboxes(iv?.TrnVerified));
            r = AddTextRow(ws, r, "Address Verified", FormatYesNoCheckboxes(iv?.AddressVerified));
            r = AddTextRow(ws, r, "Authorised Representative Verified", FormatYesNoCheckboxes(iv?.AuthorisedRepresentativeVerified));
            r = AddTextRow(ws, r, "Bank Details Verified", FormatYesNoCheckboxes(iv?.BankDetailsVerified));
            r = AddTextRow(ws, r, "Supporting Documents Complete", FormatYesNoCheckboxes(iv?.SupportingDocumentsComplete));
            r = AddTextRow(ws, r, "Public Source Review Completed, where applicable", FormatTriStateCheckboxes(iv?.PublicSourceReviewCompleted));
            r = AddTextRow(ws, r, "Supplier Approved", FormatYesNoCheckboxes(iv?.SupplierApproved));
            r = AddTextRow(ws, r, "Additional Information Required",
                $"{FormatYesNoCheckboxes(iv?.AdditionalInformationRequired)}\nDetails: {iv?.AdditionalInformationDetails ?? string.Empty}");
            r = AddTextRow(ws, r, "Referred for Tax / Compliance Review", FormatYesNoCheckboxes(iv?.ReferredForTaxComplianceReview));
            r = AddSpacerRow(ws, r);

            r = AddSubSectionBar(ws, r, "Internal Review & Approval");
            r = AddTableHeaderRow(ws, r, "Field / requirement", "Details");
            r = AddTextRow(ws, r, "Prepared By", iv?.PreparedBy);
            r = AddTextRow(ws, r, "Reviewed By", iv?.ReviewedBy);
            r = AddTextRow(ws, r, "Approved By", iv?.ApprovedBy);
            r = AddDateRow(ws, r, "Date", iv?.ReviewDate);
            AddDateRow(ws, r, "Next Review Date", iv?.NextReviewDate);

            ConfigurePdfPrintSetup(ws, titleBlockEndRow);
        }

        // ── Bulk Sheet Styling Helpers ────────────────────────────────────────

        private static void StyleBulkHeaderRow(IXLWorksheet ws, int row, int colCount)
        {
            var range = ws.Range(row, 1, row, colCount);
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(ExcelExportDefaults.NavyBarFillHex);
            range.Style.Font.FontColor = XLColor.FromHtml(ExcelExportDefaults.WhiteHex);
            range.Style.Font.Bold = true;
            range.Style.Font.FontName = ExcelExportDefaults.FontName;
            range.Style.Font.FontSize = ExcelExportDefaults.FontSize;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            range.Style.Alignment.WrapText = true;
            ApplyTableBorders(range);
            ws.Row(row).Height = 24;
        }

        private static void StyleBulkDataRow(IXLWorksheet ws, int row, int colCount)
        {
            var range = ws.Range(row, 1, row, colCount);
            range.Style.Font.FontName = ExcelExportDefaults.FontName;
            range.Style.Font.FontSize = ExcelExportDefaults.FontSize;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            range.Style.Alignment.WrapText = true;
            if (row % 2 == 1)
            {
                range.Style.Fill.BackgroundColor = XLColor.FromHtml(ExcelExportDefaults.ZebraFillHex);
            }
            ApplyTableBorders(range);
        }
    }
}
