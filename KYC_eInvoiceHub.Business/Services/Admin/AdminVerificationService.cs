using FluentValidation;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.Business.Services.Admin
{
    public class AdminVerificationService : IAdminVerificationService
    {
        public static readonly bool EnableRejectedStatus = true;

        public static readonly string[] ApprovalPrerequisites =
        {
            "StandardVerificationCompleted",
            "TradeLicenceVerified",
            "BankDetailsVerified"
        };

        private readonly AppDbContext _context;
        private readonly IDocumentRequirementService _requirementService;
        private readonly ISubmissionSnapshotStore _snapshotStore;
        private readonly IValidator<SectionIDto> _sectionIValidator;

        public AdminVerificationService(
            AppDbContext context,
            IDocumentRequirementService requirementService,
            ISubmissionSnapshotStore snapshotStore,
            IValidator<SectionIDto> sectionIValidator)
        {
            _context = context;
            _requirementService = requirementService;
            _snapshotStore = snapshotStore;
            _sectionIValidator = sectionIValidator;
        }

        public async Task<AdminDashboardStatsDto> GetDashboardStatsAsync(CancellationToken cancellationToken = default)
        {
            var suppliers = await _context.Suppliers
                .AsNoTracking()
                .Select(s => new { s.IsActive, s.OverallStatus, s.LastLoginAt, s.SubmittedAt })
                .ToListAsync(cancellationToken);

            var now = DateTime.UtcNow;
            var pendingSubmittedDates = suppliers
                .Where(s => s.OverallStatus == OverallStatus.FormSubmitted && s.SubmittedAt.HasValue)
                .Select(s => s.SubmittedAt!.Value)
                .ToList();

            int oldestPendingDays = pendingSubmittedDates.Count > 0
                ? Math.Max(0, (int)Math.Floor((now - pendingSubmittedDates.Min()).TotalDays))
                : 0;

            return new AdminDashboardStatsDto
            {
                Total = suppliers.Count,
                Active = suppliers.Count(s => s.IsActive),
                PendingSubmissions = suppliers.Count(s => s.OverallStatus == OverallStatus.FormSubmitted),
                UnderReview = suppliers.Count(s => s.OverallStatus == OverallStatus.UnderAdminReview),
                Approved = suppliers.Count(s => s.OverallStatus == OverallStatus.Approved),
                AdditionalInfoRequired = suppliers.Count(s => s.OverallStatus == OverallStatus.AdditionalInformationRequired),
                Rejected = suppliers.Count(s => s.OverallStatus == OverallStatus.Rejected),
                NeverLoggedIn = suppliers.Count(s => !s.LastLoginAt.HasValue),
                OldestPendingDays = oldestPendingDays
            };
        }

        public async Task<PagedReviewQueueResponseDto> GetSubmittedQueueAsync(
            ReviewQueueQueryDto query,
            CancellationToken cancellationToken = default)
        {
            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 1, 100);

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
                .Include(s => s.HeaderInformation)
                .Include(s => s.LegalInformation)
                .Include(s => s.EInvoiceInformation)
                .Include(s => s.RiskInformation)
                .Include(s => s.BusinessProfile)
                .Include(s => s.BankInformation)
                .Include(s => s.EnhancedVerification)
                .Include(s => s.Representatives)
                .Include(s => s.Documents)
                .Include(s => s.SubmissionHistory)
                .Where(s => reviewStatuses.Contains(s.OverallStatus));

            if (!string.IsNullOrWhiteSpace(query.Status) &&
                Enum.TryParse<OverallStatus>(query.Status, ignoreCase: true, out var parsedStatus))
            {
                q = q.Where(s => s.OverallStatus == parsedStatus);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim().ToLowerInvariant();
                q = q.Where(s =>
                    s.SupplierCode.ToLower().Contains(term) ||
                    s.Username.ToLower().Contains(term) ||
                    (s.HeaderInformation != null && s.HeaderInformation.SupplierName != null && s.HeaderInformation.SupplierName.ToLower().Contains(term)) ||
                    (s.LegalInformation != null && s.LegalInformation.LegalName.ToLower().Contains(term)));
            }

            if (query.SubmittedFrom.HasValue)
            {
                q = q.Where(s => s.SubmittedAt.HasValue && s.SubmittedAt.Value >= query.SubmittedFrom.Value);
            }

            if (query.SubmittedTo.HasValue)
            {
                q = q.Where(s => s.SubmittedAt.HasValue && s.SubmittedAt.Value <= query.SubmittedTo.Value);
            }

            var matching = await q.ToListAsync(cancellationToken);
            var now = DateTime.UtcNow;

            var projected = matching.Select(s =>
            {
                var reqs = _requirementService.EvaluateRequirements(
                    s, s.LegalInformation, s.BusinessProfile, s.EnhancedVerification, s.Representatives);

                var resubCount = s.SubmissionHistory.Count(h => h.Action == "FormResubmitted");
                var flags = RiskFlagService.Evaluate(
                    s.LegalInformation,
                    s.EInvoiceInformation,
                    s.RiskInformation,
                    s.BusinessProfile,
                    s.BankInformation,
                    s.EnhancedVerification,
                    s.Documents.ToList(),
                    reqs,
                    resubCount,
                    now);

                var latestRef = s.SubmissionHistory
                    .Where(h => h.Action is "FormSubmitted" or "FormResubmitted")
                    .OrderByDescending(h => h.CreatedAt)
                    .ThenByDescending(h => h.Id)
                    .Select(h => h.Remarks)
                    .FirstOrDefault();

                var displayName = !string.IsNullOrWhiteSpace(s.HeaderInformation?.SupplierName)
                    ? s.HeaderInformation!.SupplierName!
                    : !string.IsNullOrWhiteSpace(s.LegalInformation?.LegalName)
                        ? s.LegalInformation!.LegalName
                        : s.Username;

                int daysWaiting = s.SubmittedAt.HasValue
                    ? Math.Max(0, (int)Math.Floor((now - s.SubmittedAt.Value).TotalDays))
                    : 0;

                return new
                {
                    Entity = s,
                    Dto = new ReviewQueueItemDto
                    {
                        SupplierId = s.SupplierId,
                        SupplierCode = s.SupplierCode,
                        SupplierName = displayName,
                        Status = s.OverallStatus.ToString(),
                        SubmissionReference = latestRef,
                        SubmittedAt = s.SubmittedAt,
                        DaysWaiting = daysWaiting,
                        RiskFlagCount = RiskFlagService.CountHighAndMedium(flags)
                    }
                };
            });

            var sortBy = query.SortBy?.Trim().ToLowerInvariant();
            var desc = string.Equals(query.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);

            IEnumerable<ReviewQueueItemDto> ordered;
            if (sortBy == "submittedat")
            {
                ordered = desc
                    ? projected.OrderByDescending(x => x.Dto.SubmittedAt ?? DateTime.MinValue).Select(x => x.Dto)
                    : projected.OrderBy(x => x.Dto.SubmittedAt ?? DateTime.MaxValue).Select(x => x.Dto);
            }
            else if (sortBy == "suppliercode")
            {
                ordered = desc
                    ? projected.OrderByDescending(x => x.Dto.SupplierCode, StringComparer.OrdinalIgnoreCase).Select(x => x.Dto)
                    : projected.OrderBy(x => x.Dto.SupplierCode, StringComparer.OrdinalIgnoreCase).Select(x => x.Dto);
            }
            else if (sortBy == "status")
            {
                ordered = desc
                    ? projected.OrderByDescending(x => x.Dto.Status, StringComparer.OrdinalIgnoreCase).Select(x => x.Dto)
                    : projected.OrderBy(x => x.Dto.Status, StringComparer.OrdinalIgnoreCase).Select(x => x.Dto);
            }
            else
            {
                // Default: oldest FormSubmitted first, then other statuses by SubmittedAt asc
                ordered = projected
                    .OrderBy(x => x.Entity.OverallStatus == OverallStatus.FormSubmitted ? 0 : 1)
                    .ThenBy(x => x.Dto.SubmittedAt ?? DateTime.MaxValue)
                    .Select(x => x.Dto);
            }

            var list = ordered.ToList();
            return new PagedReviewQueueResponseDto
            {
                TotalCount = list.Count,
                Page = page,
                PageSize = pageSize,
                Items = list.Skip((page - 1) * pageSize).Take(pageSize).ToList()
            };
        }

        public async Task<FullDossierResponseDto> GetFullDossierAsync(
            int supplierId,
            int adminUserId,
            CancellationToken cancellationToken = default)
        {
            var supplier = await _context.Suppliers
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
                .Include(s => s.Declaration)
                .Include(s => s.InternalVerification)
                    .ThenInclude(iv => iv!.UpdatedByAdmin)
                .Include(s => s.SubmissionHistory)
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var now = DateTime.UtcNow;
            bool transitioned = false;

            if (supplier.OverallStatus == OverallStatus.FormSubmitted)
            {
                VerificationStatusMachine.EnsureTransition(supplier.OverallStatus, OverallStatus.UnderAdminReview);
                supplier.OverallStatus = OverallStatus.UnderAdminReview;
                supplier.UpdatedAt = now;

                if (supplier.InternalVerification == null)
                {
                    supplier.InternalVerification = new SupplierInternalVerification
                    {
                        SupplierId = supplierId,
                        ReviewStartedAt = now,
                        ReviewedByAdminId = adminUserId,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _context.SupplierInternalVerifications.Add(supplier.InternalVerification);
                }
                else
                {
                    supplier.InternalVerification.ReviewStartedAt ??= now;
                    supplier.InternalVerification.ReviewedByAdminId ??= adminUserId;
                    supplier.InternalVerification.UpdatedAt = now;
                }

                _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
                {
                    SupplierId = supplierId,
                    Action = "ReviewStarted",
                    PreviousStatus = OverallStatus.FormSubmitted.ToString(),
                    NewStatus = OverallStatus.UnderAdminReview.ToString(),
                    Remarks = "REVIEW_STARTED",
                    PerformedByRole = "Admin",
                    PerformedByUserId = adminUserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync(cancellationToken);
                transitioned = true;
            }

            var reqMap = _requirementService.EvaluateRequirements(
                supplier,
                supplier.LegalInformation,
                supplier.BusinessProfile,
                supplier.EnhancedVerification,
                supplier.Representatives);

            var uploadedByCode = supplier.Documents
                .GroupBy(d => d.DocumentTypeCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UploadedAt).First(), StringComparer.OrdinalIgnoreCase);

            var docDtos = DocumentCatalog.Items.Select(cat =>
            {
                var isReqNow = reqMap.TryGetValue(cat.Code, out var r) && r;
                uploadedByCode.TryGetValue(cat.Code, out var doc);
                string? reviewNote = doc?.ReviewNote;

                return new AdminDocumentMetadataDto
                {
                    DocumentId = doc?.Id ?? 0,
                    DocumentTypeCode = cat.Code,
                    Title = cat.Title,
                    RequirementStatus = cat.DefaultRequirement.ToString(),
                    IsRequiredNow = isReqNow,
                    OriginalFileName = doc?.FileName,
                    ContentType = doc?.ContentType,
                    FileSizeBytes = doc?.FileSizeBytes,
                    UploadStatus = doc?.UploadStatus.ToString() ?? UploadStatus.Pending.ToString(),
                    UploadedAt = doc?.UploadedAt,
                    ReviewNote = reviewNote
                };
            }).ToList();

            var resubCount = supplier.SubmissionHistory.Count(h => h.Action == "FormResubmitted");
            var riskFlags = RiskFlagService.Evaluate(
                supplier.LegalInformation,
                supplier.EInvoiceInformation,
                supplier.RiskInformation,
                supplier.BusinessProfile,
                supplier.BankInformation,
                supplier.EnhancedVerification,
                supplier.Documents.ToList(),
                reqMap,
                resubCount,
                now);

            var latestRef = supplier.SubmissionHistory
                .Where(h => h.Action is "FormSubmitted" or "FormResubmitted")
                .OrderByDescending(h => h.CreatedAt)
                .ThenByDescending(h => h.Id)
                .Select(h => h.Remarks)
                .FirstOrDefault();

            var reviewStarted = supplier.InternalVerification?.ReviewStartedAt
                ?? supplier.SubmissionHistory
                    .Where(h => h.Action == "ReviewStarted")
                    .OrderByDescending(h => h.CreatedAt)
                    .Select(h => (DateTime?)h.CreatedAt)
                    .FirstOrDefault();

            var displayName = !string.IsNullOrWhiteSpace(supplier.HeaderInformation?.SupplierName)
                ? supplier.HeaderInformation!.SupplierName!
                : !string.IsNullOrWhiteSpace(supplier.LegalInformation?.LegalName)
                    ? supplier.LegalInformation!.LegalName
                    : supplier.Username;

            int daysWaiting = supplier.SubmittedAt.HasValue
                ? Math.Max(0, (int)Math.Floor((now - supplier.SubmittedAt.Value).TotalDays))
                : 0;

            return new FullDossierResponseDto
            {
                SupplierId = supplier.SupplierId,
                SupplierCode = supplier.SupplierCode,
                SupplierName = displayName,
                Username = supplier.Username,
                Email = supplier.Email,
                Status = supplier.OverallStatus.ToString(),
                StatusTransitionedToUnderReview = transitioned,
                SubmissionReference = latestRef,
                SubmittedAt = supplier.SubmittedAt,
                ReviewStartedAt = reviewStarted,
                DaysWaiting = daysWaiting,
                RejectionReason = supplier.InternalVerification?.RejectionReason,
                IsReadOnly = VerificationStatusMachine.IsTerminal(supplier.OverallStatus),
                Header = supplier.HeaderInformation == null ? null : new HeaderSectionDto
                {
                    SupplierName = supplier.HeaderInformation.SupplierName ?? string.Empty,
                    DateSubmitted = supplier.HeaderInformation.DateSubmitted,
                    RecipientCustomer = supplier.HeaderInformation.RecipientCustomer ?? FormProgressService.RecipientCustomer,
                    SupplierReferenceCode = supplier.HeaderInformation.SupplierReferenceCode,
                    UpdatedAt = supplier.HeaderInformation.UpdatedAt
                },
                SectionA1 = supplier.LegalInformation == null ? null : new SectionA1Dto
                {
                    LegalName = supplier.LegalInformation.LegalName,
                    TradingNameDiffers = !string.IsNullOrWhiteSpace(supplier.LegalInformation.TradingName),
                    TradingName = supplier.LegalInformation.TradingName,
                    LegalForm = supplier.LegalInformation.LegalForm,
                    CountryOfIncorporation = supplier.LegalInformation.CountryOfIncorporation,
                    TradeLicenceNumber = supplier.LegalInformation.TradeLicenceNumber,
                    LicenceIssuingAuthority = supplier.LegalInformation.LicenceIssuingAuthority,
                    LicenceIssueDate = supplier.LegalInformation.LicenceIssueDate,
                    LicenceExpiryDate = supplier.LegalInformation.LicenceExpiryDate,
                    CertificateOfIncorporationNumber = supplier.LegalInformation.CertificateOfIncorporationNumber,
                    CorporateTaxNumber = supplier.LegalInformation.CorporateTaxNumber,
                    IsVatRegistered = supplier.LegalInformation.IsVatRegistered,
                    VatRegistrationNumber = supplier.LegalInformation.VatRegistrationNumber,
                    Website = supplier.LegalInformation.Website,
                    MainTelephoneNumber = supplier.LegalInformation.MainTelephoneNumber,
                    GeneralEmailAddress = supplier.LegalInformation.GeneralEmailAddress,
                    UpdatedAt = supplier.LegalInformation.UpdatedAt
                },
                SectionA2 = supplier.AddressInformation == null ? null : new SectionA2Dto
                {
                    IsActualSameAsRegistered = supplier.AddressInformation.IsActualSameAsRegistered,
                    RegisteredAddress = supplier.AddressInformation.RegisteredAddress,
                    ActualPlaceOfBusiness = supplier.AddressInformation.ActualPlaceOfBusiness,
                    AddressLine1 = supplier.AddressInformation.AddressLine1,
                    AddressLine2 = supplier.AddressInformation.AddressLine2,
                    City = supplier.AddressInformation.City,
                    EmirateStateProvince = supplier.AddressInformation.EmirateStateProvince,
                    Country = supplier.AddressInformation.Country,
                    PostalCode = supplier.AddressInformation.PostalCode,
                    POBox = supplier.AddressInformation.POBox,
                    UpdatedAt = supplier.AddressInformation.UpdatedAt
                },
                SectionA3 = supplier.EInvoiceInformation == null ? null : new SectionA3Dto
                {
                    SupplierLegalNameForEInvoicing = supplier.EInvoiceInformation.SupplierLegalNameForEInvoicing,
                    SellerTaxIdentifierTrn = supplier.EInvoiceInformation.SellerTaxIdentifierTrn,
                    SellerElectronicAddress = supplier.EInvoiceInformation.SellerElectronicAddress,
                    ElectronicAddressSchemeId = supplier.EInvoiceInformation.ElectronicAddressSchemeId,
                    LegalRegistrationIdentifier = supplier.EInvoiceInformation.LegalRegistrationIdentifier,
                    LegalRegistrationIdentifierType = supplier.EInvoiceInformation.LegalRegistrationIdentifierType,
                    CountryCode = supplier.EInvoiceInformation.CountryCode,
                    EmirateSubdivisionCode = supplier.EInvoiceInformation.EmirateSubdivisionCode,
                    PreferredEInvoicingContactEmail = supplier.EInvoiceInformation.PreferredEInvoicingContactEmail,
                    ErpAccountingSystemUsed = supplier.EInvoiceInformation.ErpAccountingSystemUsed,
                    EInvoicingServiceProvider = supplier.EInvoiceInformation.EInvoicingServiceProvider,
                    IsPeppolIdAvailable = supplier.EInvoiceInformation.IsPeppolIdAvailable,
                    PeppolIdEndpointDetails = supplier.EInvoiceInformation.PeppolIdEndpointDetails,
                    UpdatedAt = supplier.EInvoiceInformation.UpdatedAt
                },
                SectionB = supplier.Representatives.Count == 0 ? null : new SectionBDto
                {
                    Representatives = supplier.Representatives.OrderBy(r => r.RoleType).Select(r => new RepresentativeDto
                    {
                        Id = r.Id,
                        RoleType = r.RoleType.ToString(),
                        Name = r.Name,
                        Email = r.Email,
                        Phone = r.Phone,
                        IsMandatory = r.IsMandatory
                    }).ToList()
                },
                SectionC = supplier.RiskInformation == null ? null : new SectionCDto
                {
                    IsActualPlaceCompatible = supplier.RiskInformation.IsActualPlaceCompatible,
                    ActualPlaceCompatibleDetails = supplier.RiskInformation.ActualPlaceCompatibleDetails,
                    CanBeVerified = supplier.RiskInformation.CanBeVerified,
                    CanBeVerifiedDetails = supplier.RiskInformation.CanBeVerifiedDetails,
                    ChangedAddressMoreThanTwice = supplier.RiskInformation.ChangedAddressMoreThanTwice,
                    ChangedAddressDetails = supplier.RiskInformation.ChangedAddressDetails,
                    ChangedKeyEmployeesMoreThanTwice = supplier.RiskInformation.ChangedKeyEmployeesMoreThanTwice,
                    ChangedKeyEmployeesDetails = supplier.RiskInformation.ChangedKeyEmployeesDetails,
                    DisproportionateTransactions = supplier.RiskInformation.DisproportionateTransactions,
                    DisproportionateTransactionsDetails = supplier.RiskInformation.DisproportionateTransactionsDetails,
                    CommercialExplanation = supplier.RiskInformation.CommercialExplanation,
                    UpdatedAt = supplier.RiskInformation.UpdatedAt
                },
                SectionD = supplier.BusinessProfile == null ? null : new SectionDDto
                {
                    NatureOfBusiness = supplier.BusinessProfile.NatureOfBusiness,
                    MainProductsServices = supplier.BusinessProfile.MainProductsServices,
                    MainBusinessActivities = supplier.BusinessProfile.MainBusinessActivities,
                    ExpectedAnnualTransactionValue = supplier.BusinessProfile.ExpectedAnnualTransactionValue,
                    ExpectedTransactionFrequency = supplier.BusinessProfile.ExpectedTransactionFrequency,
                    CurrencyNormallyUsed = supplier.BusinessProfile.CurrencyNormallyUsed,
                    MainCountriesOfOperation = supplier.BusinessProfile.MainCountriesOfOperation,
                    ActsAsIntermediary = supplier.BusinessProfile.ActsAsIntermediary,
                    IntermediaryCommercialReason = supplier.BusinessProfile.IntermediaryCommercialReason,
                    UsesThirdPartyPaymentAccounts = supplier.BusinessProfile.UsesThirdPartyPaymentAccounts,
                    ThirdPartyPaymentExplanation = supplier.BusinessProfile.ThirdPartyPaymentExplanation,
                    UpdatedAt = supplier.BusinessProfile.UpdatedAt
                },
                SectionE = supplier.BankInformation == null ? null : new SectionEDto
                {
                    BankName = supplier.BankInformation.BankName,
                    BankCountry = supplier.BankInformation.BankCountry,
                    AccountHolderName = supplier.BankInformation.AccountHolderName,
                    IBAN = supplier.BankInformation.IBAN,
                    AccountNumber = supplier.BankInformation.AccountNumber,
                    SwiftBic = supplier.BankInformation.SwiftBic,
                    Currency = supplier.BankInformation.Currency,
                    BelongsToSupplierForBusiness = supplier.BankInformation.BelongsToSupplierForBusiness,
                    UpdatedAt = supplier.BankInformation.UpdatedAt
                },
                SectionF = supplier.EnhancedVerification == null ? null : new SectionFDto
                {
                    Threshold375kMet = supplier.EnhancedVerification.Threshold375kMet.ToString(),
                    UaeBankConfirmationAttached = supplier.EnhancedVerification.UaeBankConfirmationAttached.ToString(),
                    PublicWebsiteAvailable = supplier.EnhancedVerification.PublicWebsiteAvailable.ToString(),
                    ClientReferencesAvailable = supplier.EnhancedVerification.ClientReferencesAvailable.ToString(),
                    PublicInfoReviewed = supplier.EnhancedVerification.PublicInfoReviewed.ToString(),
                    AdverseInfoIdentified = supplier.EnhancedVerification.AdverseInfoIdentified.ToString(),
                    UpdatedAt = supplier.EnhancedVerification.UpdatedAt
                },
                Documents = docDtos,
                Declaration = supplier.Declaration == null ? null : new AdminDeclarationDto
                {
                    ConfirmTrueAccurate = supplier.Declaration.ConfirmTrueAccurate,
                    UndertakeNotifyChanges = supplier.Declaration.UndertakeNotifyChanges,
                    UnderstandComplianceUse = supplier.Declaration.UnderstandComplianceUse,
                    AuthorisedSignatoryName = supplier.Declaration.AuthorisedSignatoryName,
                    Designation = supplier.Declaration.Designation,
                    DeclarationDate = supplier.Declaration.DeclarationDate == default ? null : supplier.Declaration.DeclarationDate,
                    HasSignature = !string.IsNullOrWhiteSpace(supplier.Declaration.SignatureFilePath),
                    HasCompanyStamp = !string.IsNullOrWhiteSpace(supplier.Declaration.CompanyStampFilePath)
                },
                SectionI = MapSectionIToDto(supplier.InternalVerification),
                RiskFlags = riskFlags
            };
        }

        public async Task<SectionIDto> SaveSectionIAsync(
            int supplierId,
            int adminUserId,
            SectionIDto dto,
            CancellationToken cancellationToken = default)
        {
            var supplier = await _context.Suppliers
                .Include(s => s.InternalVerification)
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            if (VerificationStatusMachine.IsTerminal(supplier.OverallStatus))
            {
                throw new ReviewClosedException();
            }

            if (supplier.OverallStatus is not (OverallStatus.UnderAdminReview or OverallStatus.AdditionalInformationRequired))
            {
                throw new InvalidStatusTransitionException(supplier.OverallStatus, OverallStatus.UnderAdminReview);
            }

            var validationResult = await _sectionIValidator.ValidateAsync(dto, cancellationToken);
            if (!validationResult.IsValid)
            {
                throw new ValidationException(validationResult.Errors);
            }

            var existing = supplier.InternalVerification;
            var currentVersion = existing == null ? "0" : existing.UpdatedAt.Ticks.ToString();

            // Optimistic concurrency check
            if (!string.IsNullOrWhiteSpace(dto.Version) && dto.Version != currentVersion)
            {
                throw new ConcurrencyException("Section I was modified by another admin. Please reload and try again.");
            }

            var now = DateTime.UtcNow;
            if (existing != null && now.Ticks <= existing.UpdatedAt.Ticks)
            {
                now = new DateTime(existing.UpdatedAt.Ticks + 10, DateTimeKind.Utc);
            }

            if (existing == null)
            {
                existing = new SupplierInternalVerification
                {
                    SupplierId = supplierId,
                    CreatedAt = now
                };
                _context.SupplierInternalVerifications.Add(existing);
            }

            existing.SupplierCategory = NullIfWhiteSpace(dto.SupplierCategory);
            existing.StandardVerificationCompleted = dto.StandardVerificationCompleted;
            existing.EnhancedVerificationRequired = dto.EnhancedVerificationRequired;
            existing.TradeLicenceVerified = dto.TradeLicenceVerified;
            existing.TrnVerified = ParseTriState(dto.TrnVerified);
            existing.AddressVerified = dto.AddressVerified;
            existing.AuthorisedRepresentativeVerified = dto.AuthorisedRepresentativeVerified;
            existing.BankDetailsVerified = dto.BankDetailsVerified;
            existing.SupportingDocumentsComplete = dto.SupportingDocumentsComplete;
            existing.PublicSourceReviewCompleted = ParseTriState(dto.PublicSourceReviewCompleted);
            existing.SupplierApproved = dto.SupplierApproved;
            existing.AdditionalInformationRequired = dto.AdditionalInformationRequired;
            existing.AdditionalInformationDetails = dto.AdditionalInformationRequired
                ? NullIfWhiteSpace(dto.AdditionalInformationDetails)
                : NullIfWhiteSpace(dto.AdditionalInformationDetails);
            existing.ReferredForTaxComplianceReview = dto.ReferredForTaxComplianceReview;
            existing.PreparedBy = NullIfWhiteSpace(dto.PreparedBy);
            existing.ReviewedBy = NullIfWhiteSpace(dto.ReviewedBy);
            existing.ApprovedBy = NullIfWhiteSpace(dto.ApprovedBy);
            existing.ReviewDate = dto.Date;
            existing.NextReviewDate = dto.NextReviewDate;
            existing.UpdatedByAdminId = adminUserId;
            existing.UpdatedAt = now;

            // Saving Section I NEVER changes supplier.OverallStatus
            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplierId,
                Action = "SectionISaved",
                PreviousStatus = supplier.OverallStatus.ToString(),
                NewStatus = supplier.OverallStatus.ToString(),
                Remarks = "SECTION_I",
                PerformedByRole = "Admin",
                PerformedByUserId = adminUserId,
                CreatedAt = now
            });

            await _context.SaveChangesAsync(cancellationToken);

            // Re-set exact monotonic UpdatedAt if AppDbContext.SaveChangesAsync overwrote with identical tick
            if (existing.UpdatedAt.Ticks.ToString() == currentVersion)
            {
                existing.UpdatedAt = new DateTime(existing.UpdatedAt.Ticks + 10, DateTimeKind.Utc);
                await _context.SaveChangesAsync(cancellationToken);
            }

            var adminName = await _context.AdminUsers
                .AsNoTracking()
                .Where(a => a.AdminUserId == adminUserId)
                .Select(a => a.Username)
                .FirstOrDefaultAsync(cancellationToken);

            var resultDto = MapSectionIToDto(existing);
            resultDto.LastSavedByAdmin = adminName;
            return resultDto;
        }

        public async Task<AdminActionResultDto> RequestInfoAsync(
            int supplierId,
            int adminUserId,
            RequestInfoBodyDto dto,
            CancellationToken cancellationToken = default)
        {
            var details = dto.Details?.Trim() ?? string.Empty;
            if (details.Length < 10 || details.Length > 2000)
            {
                throw new ArgumentException("Details must be between 10 and 2000 characters.");
            }

            var supplier = await _context.Suppliers
                .Include(s => s.InternalVerification)
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var prev = supplier.OverallStatus;
            VerificationStatusMachine.EnsureTransition(prev, OverallStatus.AdditionalInformationRequired);

            var now = DateTime.UtcNow;
            supplier.OverallStatus = OverallStatus.AdditionalInformationRequired;
            supplier.UpdatedAt = now;

            var iv = supplier.InternalVerification;
            if (iv == null)
            {
                iv = new SupplierInternalVerification
                {
                    SupplierId = supplierId,
                    CreatedAt = now
                };
                _context.SupplierInternalVerifications.Add(iv);
            }

            iv.AdditionalInformationRequired = true;
            iv.AdditionalInformationDetails = details;
            iv.UpdatedByAdminId = adminUserId;
            iv.UpdatedAt = now;

            // History remarks hold short code only (full text lives in AdditionalInformationDetails column)
            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplierId,
                Action = "AdditionalInfoRequested",
                PreviousStatus = prev.ToString(),
                NewStatus = OverallStatus.AdditionalInformationRequired.ToString(),
                Remarks = "INFO_REQUESTED",
                PerformedByRole = "Admin",
                PerformedByUserId = adminUserId,
                CreatedAt = now
            });

            await _context.SaveChangesAsync(cancellationToken);

            return new AdminActionResultDto
            {
                SupplierId = supplierId,
                PreviousStatus = prev.ToString(),
                NewStatus = OverallStatus.AdditionalInformationRequired.ToString(),
                ActionedAt = now
            };
        }

        public async Task<AdminActionResultDto> ApproveAsync(
            int supplierId,
            int adminUserId,
            ApproveSupplierBodyDto? dto,
            CancellationToken cancellationToken = default)
        {
            var supplier = await _context.Suppliers
                .Include(s => s.InternalVerification)
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var prev = supplier.OverallStatus;
            VerificationStatusMachine.EnsureTransition(prev, OverallStatus.Approved);

            var iv = supplier.InternalVerification;
            var unmet = new List<string>();

            if (iv == null || !iv.StandardVerificationCompleted)
                unmet.Add("StandardVerificationCompleted");
            if (iv == null || !iv.TradeLicenceVerified)
                unmet.Add("TradeLicenceVerified");
            if (iv == null || !iv.BankDetailsVerified)
                unmet.Add("BankDetailsVerified");

            var approvedBy = !string.IsNullOrWhiteSpace(dto?.ApprovedBy)
                ? dto!.ApprovedBy!.Trim()
                : iv?.ApprovedBy?.Trim();

            var nextReviewDate = dto?.NextReviewDate ?? iv?.NextReviewDate;

            if (string.IsNullOrWhiteSpace(approvedBy))
                unmet.Add("ApprovedBy");
            if (!nextReviewDate.HasValue || nextReviewDate.Value.Date <= DateTime.UtcNow.Date)
                unmet.Add("NextReviewDate");

            if (unmet.Count > 0)
            {
                throw new PrerequisitesNotMetException(unmet);
            }

            var now = DateTime.UtcNow;
            supplier.OverallStatus = OverallStatus.Approved;
            supplier.UpdatedAt = now;

            iv!.SupplierApproved = true;
            iv.ApprovedBy = approvedBy;
            iv.ReviewDate = now.Date;
            iv.NextReviewDate = nextReviewDate!.Value.Date;
            iv.UpdatedByAdminId = adminUserId;
            iv.UpdatedAt = now;

            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplierId,
                Action = "SupplierApproved",
                PreviousStatus = prev.ToString(),
                NewStatus = OverallStatus.Approved.ToString(),
                Remarks = "APPROVED",
                PerformedByRole = "Admin",
                PerformedByUserId = adminUserId,
                CreatedAt = now
            });

            await _context.SaveChangesAsync(cancellationToken);

            return new AdminActionResultDto
            {
                SupplierId = supplierId,
                PreviousStatus = prev.ToString(),
                NewStatus = OverallStatus.Approved.ToString(),
                ActionedAt = now
            };
        }

        public async Task<AdminActionResultDto> RejectAsync(
            int supplierId,
            int adminUserId,
            RejectSupplierBodyDto dto,
            CancellationToken cancellationToken = default)
        {
            var reason = dto.Reason?.Trim() ?? string.Empty;
            if (reason.Length < 10 || reason.Length > 1000)
            {
                throw new ArgumentException("Rejection reason must be between 10 and 1000 characters.");
            }

            var supplier = await _context.Suppliers
                .Include(s => s.InternalVerification)
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var prev = supplier.OverallStatus;
            VerificationStatusMachine.EnsureTransition(prev, OverallStatus.Rejected);

            var now = DateTime.UtcNow;
            supplier.OverallStatus = OverallStatus.Rejected;
            supplier.UpdatedAt = now;

            if (supplier.InternalVerification == null)
            {
                supplier.InternalVerification = new SupplierInternalVerification
                {
                    SupplierId = supplierId,
                    SupplierApproved = false,
                    RejectionReason = reason,
                    UpdatedByAdminId = adminUserId,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _context.SupplierInternalVerifications.Add(supplier.InternalVerification);
            }
            else
            {
                supplier.InternalVerification.SupplierApproved = false;
                supplier.InternalVerification.RejectionReason = reason;
                supplier.InternalVerification.UpdatedByAdminId = adminUserId;
                supplier.InternalVerification.UpdatedAt = now;
            }

            // History remarks hold short code only (full reason stored in its own column / store)
            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplierId,
                Action = "SupplierRejected",
                PreviousStatus = prev.ToString(),
                NewStatus = OverallStatus.Rejected.ToString(),
                Remarks = "REJECTED",
                PerformedByRole = "Admin",
                PerformedByUserId = adminUserId,
                CreatedAt = now
            });

            await _context.SaveChangesAsync(cancellationToken);

            return new AdminActionResultDto
            {
                SupplierId = supplierId,
                PreviousStatus = prev.ToString(),
                NewStatus = OverallStatus.Rejected.ToString(),
                ActionedAt = now
            };
        }

        public async Task<AdminDocumentMetadataDto> ReviewDocumentAsync(
            int supplierId,
            int documentId,
            int adminUserId,
            DocumentReviewBodyDto dto,
            CancellationToken cancellationToken = default)
        {
            if (!Enum.TryParse<UploadStatus>(dto.Decision, ignoreCase: true, out var targetStatus) ||
                targetStatus is not (UploadStatus.Verified or UploadStatus.Rejected))
            {
                throw new ArgumentException("Decision must be 'Verified' or 'Rejected'.");
            }

            var note = dto.Note?.Trim();
            if (!string.IsNullOrEmpty(note) && note.Length > 500)
            {
                throw new ArgumentException("Note cannot exceed 500 characters.");
            }

            var supplier = await _context.Suppliers
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var doc = await _context.SupplierDocuments
                .FirstOrDefaultAsync(d => d.Id == documentId && d.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Document not found.");

            var now = DateTime.UtcNow;
            doc.UploadStatus = targetStatus;
            doc.ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note;
            doc.UpdatedAt = now;

            // History remarks hold document type code only (never file names or notes)
            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplierId,
                Action = targetStatus == UploadStatus.Verified ? "DocumentVerified" : "DocumentRejected",
                PreviousStatus = supplier.OverallStatus.ToString(),
                NewStatus = supplier.OverallStatus.ToString(),
                Remarks = doc.DocumentTypeCode,
                PerformedByRole = "Admin",
                PerformedByUserId = adminUserId,
                CreatedAt = now
            });

            await _context.SaveChangesAsync(cancellationToken);

            var cat = DocumentCatalog.Items.FirstOrDefault(c =>
                string.Equals(c.Code, doc.DocumentTypeCode, StringComparison.OrdinalIgnoreCase));

            return new AdminDocumentMetadataDto
            {
                DocumentId = doc.Id,
                DocumentTypeCode = doc.DocumentTypeCode,
                Title = cat?.Title ?? doc.DocumentName,
                RequirementStatus = doc.RequirementStatus.ToString(),
                IsRequiredNow = doc.RequirementStatus == RequirementStatus.Required,
                OriginalFileName = doc.FileName,
                ContentType = doc.ContentType,
                FileSizeBytes = doc.FileSizeBytes,
                UploadStatus = doc.UploadStatus.ToString(),
                UploadedAt = doc.UploadedAt,
                ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note
            };
        }

        public async Task<List<AuditHistoryItemDto>> GetHistoryAsync(
            int supplierId,
            CancellationToken cancellationToken = default)
        {
            var exists = await _context.Suppliers.AsNoTracking().AnyAsync(s => s.SupplierId == supplierId, cancellationToken);
            if (!exists) throw new KeyNotFoundException("Supplier not found.");

            var rows = await _context.SupplierSubmissionHistory
                .AsNoTracking()
                .Where(h => h.SupplierId == supplierId)
                .OrderByDescending(h => h.CreatedAt)
                .ThenByDescending(h => h.Id)
                .ToListAsync(cancellationToken);

            var adminIds = rows
                .Where(r => string.Equals(r.PerformedByRole, "Admin", StringComparison.OrdinalIgnoreCase))
                .Select(r => r.PerformedByUserId)
                .Distinct()
                .ToList();

            var adminNames = await _context.AdminUsers
                .AsNoTracking()
                .Where(a => adminIds.Contains(a.AdminUserId))
                .ToDictionaryAsync(a => a.AdminUserId, a => a.Username, cancellationToken);

            return rows.Select(r => new AuditHistoryItemDto
            {
                Id = r.Id,
                Action = r.Action,
                PreviousStatus = r.PreviousStatus,
                NewStatus = r.NewStatus,
                PerformedByRole = r.PerformedByRole,
                PerformedByUserId = r.PerformedByUserId,
                PerformedByUsername = string.Equals(r.PerformedByRole, "Admin", StringComparison.OrdinalIgnoreCase) &&
                                      adminNames.TryGetValue(r.PerformedByUserId, out var name)
                    ? name
                    : null,
                Remarks = r.Remarks,
                CreatedAt = r.CreatedAt
            }).ToList();
        }

        public async Task<List<SnapshotSummaryDto>> GetSnapshotsAsync(
            int supplierId,
            CancellationToken cancellationToken = default)
        {
            var exists = await _context.Suppliers.AsNoTracking().AnyAsync(s => s.SupplierId == supplierId, cancellationToken);
            if (!exists) throw new KeyNotFoundException("Supplier not found.");

            var list = await _snapshotStore.GetSnapshotsForSupplierAsync(supplierId, cancellationToken);
            return list
                .OrderByDescending(s => s.Version)
                .Select(s => new SnapshotSummaryDto
                {
                    Id = s.Id,
                    Version = s.Version,
                    SubmissionReference = s.SubmissionReference,
                    SubmittedAt = s.SubmittedAt,
                    DataHash = s.DataHash
                }).ToList();
        }

        public async Task<SubmissionSnapshotRecordDto?> GetSnapshotByVersionAsync(
            int supplierId,
            int version,
            CancellationToken cancellationToken = default)
        {
            var exists = await _context.Suppliers.AsNoTracking().AnyAsync(s => s.SupplierId == supplierId, cancellationToken);
            if (!exists) throw new KeyNotFoundException("Supplier not found.");

            return await _snapshotStore.GetSnapshotByVersionAsync(supplierId, version, cancellationToken);
        }

        private static SectionIDto MapSectionIToDto(SupplierInternalVerification? iv)
        {
            if (iv == null)
            {
                return new SectionIDto
                {
                    TrnVerified = TriStateOption.NA.ToString(),
                    PublicSourceReviewCompleted = TriStateOption.NA.ToString(),
                    Version = "0"
                };
            }

            return new SectionIDto
            {
                SupplierCategory = iv.SupplierCategory,
                StandardVerificationCompleted = iv.StandardVerificationCompleted,
                EnhancedVerificationRequired = iv.EnhancedVerificationRequired,
                TradeLicenceVerified = iv.TradeLicenceVerified,
                TrnVerified = iv.TrnVerified.ToString(),
                AddressVerified = iv.AddressVerified,
                AuthorisedRepresentativeVerified = iv.AuthorisedRepresentativeVerified,
                BankDetailsVerified = iv.BankDetailsVerified,
                SupportingDocumentsComplete = iv.SupportingDocumentsComplete,
                PublicSourceReviewCompleted = iv.PublicSourceReviewCompleted.ToString(),
                SupplierApproved = iv.SupplierApproved,
                AdditionalInformationRequired = iv.AdditionalInformationRequired,
                AdditionalInformationDetails = iv.AdditionalInformationDetails,
                ReferredForTaxComplianceReview = iv.ReferredForTaxComplianceReview,
                PreparedBy = iv.PreparedBy,
                ReviewedBy = iv.ReviewedBy,
                ApprovedBy = iv.ApprovedBy,
                Date = iv.ReviewDate,
                NextReviewDate = iv.NextReviewDate,
                Version = iv.UpdatedAt.Ticks.ToString(),
                LastSavedByAdmin = iv.UpdatedByAdmin?.Username,
                UpdatedAt = iv.UpdatedAt
            };
        }

        private static TriStateOption ParseTriState(string? val)
        {
            if (string.Equals(val, "Yes", StringComparison.OrdinalIgnoreCase)) return TriStateOption.Yes;
            if (string.Equals(val, "No", StringComparison.OrdinalIgnoreCase)) return TriStateOption.No;
            return TriStateOption.NA;
        }

        private static string? NullIfWhiteSpace(string? val) =>
            string.IsNullOrWhiteSpace(val) ? null : val.Trim();
    }
}
