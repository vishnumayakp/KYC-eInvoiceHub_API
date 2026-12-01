using KYC_eInvoiceHub.Business.DTOs.SupplierForm;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.Business.Services
{
    /// <summary>
    /// Single source of truth for supplier form progress. Reused by /supplier/me,
    /// /supplier/form endpoints, per-section save and final submission.
    /// Never reads or returns Section I data except the dedicated safe AdminRemarks text
    /// when OverallStatus is AdditionalInformationRequired.
    /// </summary>
    public class FormProgressService : IFormProgressService
    {
        public const string RecipientCustomer = "Safari Hypermarket LLC";

        /// <summary>Ordered section codes. Section I is intentionally excluded.</summary>
        public static readonly IReadOnlyList<string> OrderedSectionCodes = new[]
        {
            SectionCode.HEADER, SectionCode.A1, SectionCode.A2, SectionCode.A3, SectionCode.B,
            SectionCode.C, SectionCode.D, SectionCode.E, SectionCode.F, SectionCode.G, SectionCode.H
        };

        public static readonly IReadOnlyDictionary<string, string> SectionTitles = new Dictionary<string, string>
        {
            [SectionCode.HEADER] = "Initial Information",
            [SectionCode.A1] = "Supplier Legal Information",
            [SectionCode.A2] = "Registered and Business Address",
            [SectionCode.A3] = "UAE e-Invoicing Information",
            [SectionCode.B] = "Authorised Representatives",
            [SectionCode.C] = "Business Premises & Risk",
            [SectionCode.D] = "Business & Transaction Profile",
            [SectionCode.E] = "Bank Information",
            [SectionCode.F] = "Enhanced Verification",
            [SectionCode.G] = "Documents",
            [SectionCode.H] = "Declaration & Consent"
        };

        public static int TotalSections => OrderedSectionCodes.Count;

        private static readonly OverallStatus[] LockedStatuses =
        {
            OverallStatus.FormSubmitted, OverallStatus.UnderAdminReview, OverallStatus.Approved, OverallStatus.Rejected
        };

        private readonly AppDbContext _context;
        private readonly ISectionService<DTOs.SupplierForm.Sections.HeaderSectionDto>? _headerService;
        private readonly ISectionService<DTOs.SupplierForm.Sections.SectionA1Dto>? _a1Service;
        private readonly ISectionService<DTOs.SupplierForm.Sections.SectionA2Dto>? _a2Service;
        private readonly ISectionService<DTOs.SupplierForm.Sections.SectionA3Dto>? _a3Service;
        private readonly IDocumentService? _documentService;
        private readonly ISubmissionService _submissionService;

        public FormProgressService(AppDbContext context)
        {
            _context = context;
            _submissionService = new SubmissionService(context);
        }

        public FormProgressService(
            AppDbContext context,
            ISectionService<DTOs.SupplierForm.Sections.HeaderSectionDto>? headerService,
            ISectionService<DTOs.SupplierForm.Sections.SectionA1Dto>? a1Service,
            ISectionService<DTOs.SupplierForm.Sections.SectionA2Dto>? a2Service,
            ISectionService<DTOs.SupplierForm.Sections.SectionA3Dto>? a3Service,
            IDocumentService? documentService = null,
            ISubmissionService? submissionService = null)
        {
            _context = context;
            _headerService = headerService;
            _a1Service = a1Service;
            _a2Service = a2Service;
            _a3Service = a3Service;
            _documentService = documentService;
            _submissionService = submissionService ?? new SubmissionService(context);
        }

        // ─── Pure helpers (no DB) ────────────────────────────────────────────

        public static bool IsLocked(OverallStatus status) =>
            status is OverallStatus.FormSubmitted or OverallStatus.UnderAdminReview or OverallStatus.Approved;

        /// <summary>Ordered list of the 11 sections; codes without a row are reported as NotStarted.</summary>
        public static List<SectionSummaryDto> BuildSections(IEnumerable<SupplierSectionStatus> statuses)
        {
            var map = statuses
                .Where(s => SectionTitles.ContainsKey(s.SectionCode))
                .GroupBy(s => s.SectionCode)
                .ToDictionary(g => g.Key, g => g.First());

            return OrderedSectionCodes.Select(code =>
            {
                map.TryGetValue(code, out var row);
                return new SectionSummaryDto
                {
                    SectionCode = code,
                    Title = SectionTitles[code],
                    Status = (row?.Status ?? SectionStatus.NotStarted).ToString(),
                    LastSavedAt = row?.LastSavedAt
                };
            }).ToList();
        }

        /// <summary>completionPercent = Completed sections / 11, rounded.</summary>
        public static CompletionResult CalculateCompletion(IEnumerable<SupplierSectionStatus> statuses, OverallStatus? overallStatus = null)
        {
            if (overallStatus is OverallStatus.FormSubmitted or OverallStatus.Approved)
            {
                return new CompletionResult
                {
                    CompletedCount = TotalSections,
                    TotalSections = TotalSections,
                    CompletionPercent = 100
                };
            }

            var completed = statuses
                .Where(s => SectionTitles.ContainsKey(s.SectionCode) && s.Status == SectionStatus.Completed)
                .Select(s => s.SectionCode)
                .Distinct()
                .Count();

            return new CompletionResult
            {
                CompletedCount = completed,
                TotalSections = TotalSections,
                CompletionPercent = (int)Math.Round(completed * 100.0 / TotalSections, MidpointRounding.AwayFromZero)
            };
        }

        /// <summary>All sections that are not Completed, in form order.</summary>
        public static List<MissingSectionDto> GetMissingSections(IEnumerable<SupplierSectionStatus> statuses)
        {
            return BuildSections(statuses)
                .Where(s => s.Status != SectionStatus.Completed.ToString())
                .Select(s => new MissingSectionDto { SectionCode = s.SectionCode, Title = s.Title })
                .ToList();
        }

        // ─── DB-backed operations ────────────────────────────────────────────

        public async Task<List<SupplierSectionStatus>> EnsureSectionStatusesAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            var rows = await _context.SupplierSectionStatuses
                .Where(s => s.SupplierId == supplierId)
                .ToListAsync(cancellationToken);

            var existing = rows.Select(r => r.SectionCode).ToHashSet(StringComparer.Ordinal);
            var missing = OrderedSectionCodes.Where(c => !existing.Contains(c)).ToList();

            if (missing.Count > 0)
            {
                foreach (var code in missing)
                {
                    var row = new SupplierSectionStatus
                    {
                        SupplierId = supplierId,
                        SectionCode = code,
                        Status = SectionStatus.NotStarted
                    };
                    _context.SupplierSectionStatuses.Add(row);
                    rows.Add(row);
                }
                await _context.SaveChangesAsync(cancellationToken);
            }

            return rows;
        }

        private async Task<string?> GetSafeAdminRemarksAsync(int supplierId, OverallStatus status, CancellationToken cancellationToken)
        {
            if (status != OverallStatus.AdditionalInformationRequired)
                return null;

            // Dedicated safe query projecting ONLY AdditionalInformationDetails text
            var details = await _context.SupplierInternalVerifications
                .AsNoTracking()
                .Where(iv => iv.SupplierId == supplierId)
                .Select(iv => iv.AdditionalInformationDetails)
                .FirstOrDefaultAsync(cancellationToken);

            return string.IsNullOrWhiteSpace(details) ? null : details.Trim();
        }

        private async Task<string?> GetLatestSubmissionReferenceAsync(int supplierId, CancellationToken cancellationToken)
        {
            return await _context.SupplierSubmissionHistory
                .AsNoTracking()
                .Where(h => h.SupplierId == supplierId &&
                            (h.Action == "FormSubmitted" || h.Action == "FormResubmitted"))
                .OrderByDescending(h => h.CreatedAt)
                .ThenByDescending(h => h.Id)
                .Select(h => h.Remarks)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<FormStatusResponseDto> GetFormStatusAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            var supplierInfo = await _context.Suppliers
                .AsNoTracking()
                .Where(s => s.SupplierId == supplierId)
                .Select(s => new { s.OverallStatus, s.SubmittedAt })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var rows = await EnsureSectionStatusesAsync(supplierId, cancellationToken);
            var completion = CalculateCompletion(rows, supplierInfo.OverallStatus);
            var report = await _submissionService.ValidateForSubmissionAsync(supplierId, cancellationToken);
            var adminRemarks = await GetSafeAdminRemarksAsync(supplierId, supplierInfo.OverallStatus, cancellationToken);
            var submissionRef = await GetLatestSubmissionReferenceAsync(supplierId, cancellationToken);

            var missingFromReport = report.Sections
                .Where(s => !s.IsComplete)
                .Select(s => new MissingSectionDto { SectionCode = s.SectionCode, Title = s.Title })
                .ToList();

            var missingByStatus = GetMissingSections(rows);

            return new FormStatusResponseDto
            {
                OverallStatus = supplierInfo.OverallStatus.ToString(),
                CompletionPercent = completion.CompletionPercent,
                CompletedCount = completion.CompletedCount,
                TotalSections = completion.TotalSections,
                CanSubmit = report.CanSubmit,
                MissingSections = missingByStatus,
                Sections = BuildSections(rows),
                AdminRemarks = adminRemarks,
                SubmissionReference = submissionRef,
                SubmittedAt = supplierInfo.SubmittedAt,
                MissingDocuments = report.MissingDocuments,
                CrossSectionErrors = report.CrossSectionErrors,
                Warnings = report.Warnings,
                Report = report
            };
        }

        public async Task<FormSkeletonResponseDto> GetFormSkeletonAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            var supplier = await _context.Suppliers
                .AsNoTracking()
                .Where(s => s.SupplierId == supplierId)
                .Select(s => new
                {
                    s.SupplierCode,
                    s.Username,
                    s.LastLoginAt,
                    s.OverallStatus,
                    s.SubmittedAt,
                    HeaderName = s.HeaderInformation != null ? s.HeaderInformation.SupplierName : null
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var rows = await EnsureSectionStatusesAsync(supplierId, cancellationToken);
            var adminRemarks = await GetSafeAdminRemarksAsync(supplierId, supplier.OverallStatus, cancellationToken);
            var submissionRef = await GetLatestSubmissionReferenceAsync(supplierId, cancellationToken);

            DTOs.SupplierForm.Sections.FullFormDataDto? fullData = null;
            if (_headerService != null && _a1Service != null && _a2Service != null && _a3Service != null)
            {
                var decl = await _context.SupplierDeclarations.AsNoTracking().FirstOrDefaultAsync(d => d.SupplierId == supplierId, cancellationToken);
                var secG = _documentService != null ? await _documentService.GetSectionGAsync(supplierId, cancellationToken) : null;

                fullData = new DTOs.SupplierForm.Sections.FullFormDataDto
                {
                    Header = await _headerService.GetAsync(supplierId, cancellationToken),
                    SectionA1 = await _a1Service.GetAsync(supplierId, cancellationToken),
                    SectionA2 = await _a2Service.GetAsync(supplierId, cancellationToken),
                    SectionA3 = await _a3Service.GetAsync(supplierId, cancellationToken),
                    SectionG = secG,
                    Declaration = new DTOs.SupplierForm.Sections.DeclarationMetadataDto
                    {
                        HasSignature = !string.IsNullOrWhiteSpace(decl?.SignatureFilePath),
                        HasCompanyStamp = !string.IsNullOrWhiteSpace(decl?.CompanyStampFilePath)
                    }
                };
            }

            return new FormSkeletonResponseDto
            {
                SupplierCode = supplier.SupplierCode,
                SupplierName = string.IsNullOrWhiteSpace(supplier.HeaderName) ? supplier.Username : supplier.HeaderName!,
                Username = supplier.Username,
                LastLoginAt = supplier.LastLoginAt,
                RecipientCustomer = RecipientCustomer,
                OverallStatus = supplier.OverallStatus.ToString(),
                IsLocked = IsLocked(supplier.OverallStatus),
                SubmissionReference = submissionRef,
                SubmittedAt = supplier.SubmittedAt,
                AdminRemarks = adminRemarks,
                Sections = BuildSections(rows),
                Data = fullData
            };
        }
    }
}
