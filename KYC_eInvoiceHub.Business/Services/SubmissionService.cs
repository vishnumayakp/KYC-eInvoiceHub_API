using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation.Results;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Validation;
using KYC_eInvoiceHub.Business.Validators.Sections;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.Business.Services
{
    public class EfSubmissionSnapshotStore : ISubmissionSnapshotStore
    {
        private readonly AppDbContext _context;

        public EfSubmissionSnapshotStore(AppDbContext context)
        {
            _context = context;
        }

        public async Task<SubmissionSnapshotRecordDto> SaveSnapshotAsync(
            int supplierId,
            int version,
            string submissionReference,
            DateTime submittedAt,
            string dataJson,
            string dataHash,
            CancellationToken cancellationToken = default)
        {
            var entity = new SupplierSubmissionSnapshot
            {
                SupplierId = supplierId,
                Version = version,
                SubmissionReference = submissionReference,
                SubmittedAt = submittedAt,
                DataJson = dataJson,
                DataHash = dataHash
            };

            _context.SupplierSubmissionSnapshots.Add(entity);
            await _context.SaveChangesAsync(cancellationToken);

            return new SubmissionSnapshotRecordDto
            {
                Id = entity.Id,
                SupplierId = entity.SupplierId,
                Version = entity.Version,
                SubmissionReference = entity.SubmissionReference,
                SubmittedAt = entity.SubmittedAt,
                DataJson = entity.DataJson,
                DataHash = entity.DataHash
            };
        }

        public async Task<IReadOnlyList<SubmissionSnapshotRecordDto>> GetSnapshotsForSupplierAsync(
            int supplierId,
            CancellationToken cancellationToken = default)
        {
            return await _context.SupplierSubmissionSnapshots
                .AsNoTracking()
                .Where(s => s.SupplierId == supplierId)
                .OrderBy(s => s.Version)
                .Select(s => new SubmissionSnapshotRecordDto
                {
                    Id = s.Id,
                    SupplierId = s.SupplierId,
                    Version = s.Version,
                    SubmissionReference = s.SubmissionReference,
                    SubmittedAt = s.SubmittedAt,
                    DataJson = s.DataJson,
                    DataHash = s.DataHash
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<SubmissionSnapshotRecordDto?> GetSnapshotByVersionAsync(
            int supplierId,
            int version,
            CancellationToken cancellationToken = default)
        {
            return await _context.SupplierSubmissionSnapshots
                .AsNoTracking()
                .Where(s => s.SupplierId == supplierId && s.Version == version)
                .Select(s => new SubmissionSnapshotRecordDto
                {
                    Id = s.Id,
                    SupplierId = s.SupplierId,
                    Version = s.Version,
                    SubmissionReference = s.SubmissionReference,
                    SubmittedAt = s.SubmittedAt,
                    DataJson = s.DataJson,
                    DataHash = s.DataHash
                })
                .FirstOrDefaultAsync(cancellationToken);
        }
    }

    public class InMemorySubmissionSnapshotStore : ISubmissionSnapshotStore
    {
        public static readonly InMemorySubmissionSnapshotStore Default = new();

        private readonly ConcurrentDictionary<int, List<SubmissionSnapshotRecordDto>> _store = new();
        private int _nextId = 1;

        public Task<SubmissionSnapshotRecordDto> SaveSnapshotAsync(
            int supplierId,
            int version,
            string submissionReference,
            DateTime submittedAt,
            string dataJson,
            string dataHash,
            CancellationToken cancellationToken = default)
        {
            var record = new SubmissionSnapshotRecordDto
            {
                Id = Interlocked.Increment(ref _nextId),
                SupplierId = supplierId,
                Version = version,
                SubmissionReference = submissionReference,
                SubmittedAt = submittedAt,
                DataJson = dataJson,
                DataHash = dataHash
            };

            var list = _store.GetOrAdd(supplierId, _ => new List<SubmissionSnapshotRecordDto>());
            lock (list)
            {
                list.RemoveAll(s => s.Version == version);
                list.Add(record);
            }

            return Task.FromResult(record);
        }

        public Task<IReadOnlyList<SubmissionSnapshotRecordDto>> GetSnapshotsForSupplierAsync(
            int supplierId,
            CancellationToken cancellationToken = default)
        {
            if (!_store.TryGetValue(supplierId, out var list))
                return Task.FromResult<IReadOnlyList<SubmissionSnapshotRecordDto>>(Array.Empty<SubmissionSnapshotRecordDto>());

            lock (list)
            {
                return Task.FromResult<IReadOnlyList<SubmissionSnapshotRecordDto>>(
                    list.OrderBy(s => s.Version).ToList());
            }
        }

        public Task<SubmissionSnapshotRecordDto?> GetSnapshotByVersionAsync(
            int supplierId,
            int version,
            CancellationToken cancellationToken = default)
        {
            if (!_store.TryGetValue(supplierId, out var list))
                return Task.FromResult<SubmissionSnapshotRecordDto?>(null);

            lock (list)
            {
                return Task.FromResult(list.FirstOrDefault(s => s.Version == version));
            }
        }
    }

    public class SubmissionService : ISubmissionService
    {
        public const bool RequireCompanyStamp = true;

        private static readonly ConcurrentDictionary<int, SemaphoreSlim> SupplierLocks = new();

        private static readonly RepresentativeRole[] MandatoryRoles =
        {
            RepresentativeRole.CompanyHeadCeo,
            RepresentativeRole.SalesManager,
            RepresentativeRole.SalesSupervisor,
            RepresentativeRole.SalesMan
        };

        private readonly AppDbContext _context;
        private readonly IDocumentRequirementService _requirementService;
        private readonly ISubmissionSnapshotStore _snapshotStore;

        public SubmissionService(
            AppDbContext context,
            IDocumentRequirementService? requirementService = null,
            ISubmissionSnapshotStore? snapshotStore = null)
        {
            _context = context;
            _requirementService = requirementService ?? new DocumentRequirementService(context);
            _snapshotStore = snapshotStore ?? new EfSubmissionSnapshotStore(context);
        }

        public async Task<SubmissionValidationReportDto> ValidateForSubmissionAsync(
            int supplierId,
            CancellationToken cancellationToken = default)
        {
            var supplier = await _context.Suppliers
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var headerEntity = await _context.SupplierHeaderInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var a1Entity = await _context.SupplierLegalInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var a2Entity = await _context.SupplierAddressInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var a3Entity = await _context.SupplierEInvoiceInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var bEntities = await _context.SupplierRepresentatives.AsNoTracking().Where(x => x.SupplierId == supplierId).ToListAsync(cancellationToken);
            var cEntity = await _context.SupplierRiskInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var dEntity = await _context.SupplierBusinessProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var eEntity = await _context.SupplierBankInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var fEntity = await _context.SupplierEnhancedVerification.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var gEntities = await _context.SupplierDocuments.AsNoTracking().Where(x => x.SupplierId == supplierId).ToListAsync(cancellationToken);
            var hEntity = await _context.SupplierDeclarations.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);

            var report = new SubmissionValidationReportDto();

            // 1. HEADER
            HeaderSectionDto? headerDto = null;
            var headerReport = CreateSectionReport(SectionCode.HEADER);
            if (headerEntity == null)
            {
                AddMissingSectionError(headerReport);
            }
            else
            {
                headerDto = new HeaderSectionDto
                {
                    SupplierName = headerEntity.SupplierName ?? string.Empty,
                    DateSubmitted = headerEntity.DateSubmitted,
                    RecipientCustomer = headerEntity.RecipientCustomer ?? FormProgressService.RecipientCustomer,
                    SupplierReferenceCode = headerEntity.SupplierReferenceCode
                };
                AddFluentErrors(headerReport, new HeaderSectionValidator().Validate(headerDto));
            }
            FinalizeSectionReport(headerReport);
            report.Sections.Add(headerReport);

            // 2. Section A1
            SectionA1Dto? a1Dto = null;
            var a1Report = CreateSectionReport(SectionCode.A1);
            if (a1Entity == null)
            {
                AddMissingSectionError(a1Report);
            }
            else
            {
                a1Dto = new SectionA1Dto
                {
                    LegalName = a1Entity.LegalName,
                    TradingNameDiffers = !string.IsNullOrWhiteSpace(a1Entity.TradingName),
                    TradingName = a1Entity.TradingName,
                    LegalForm = a1Entity.LegalForm,
                    CountryOfIncorporation = a1Entity.CountryOfIncorporation,
                    TradeLicenceNumber = a1Entity.TradeLicenceNumber,
                    LicenceIssuingAuthority = a1Entity.LicenceIssuingAuthority,
                    LicenceIssueDate = a1Entity.LicenceIssueDate,
                    LicenceExpiryDate = a1Entity.LicenceExpiryDate,
                    CertificateOfIncorporationNumber = a1Entity.CertificateOfIncorporationNumber,
                    CorporateTaxNumber = a1Entity.CorporateTaxNumber,
                    IsVatRegistered = a1Entity.IsVatRegistered,
                    VatRegistrationNumber = a1Entity.VatRegistrationNumber,
                    Website = a1Entity.Website,
                    MainTelephoneNumber = a1Entity.MainTelephoneNumber,
                    GeneralEmailAddress = a1Entity.GeneralEmailAddress
                };
                AddFluentErrors(a1Report, new SectionA1Validator().Validate(a1Dto));
            }
            FinalizeSectionReport(a1Report);
            report.Sections.Add(a1Report);

            // 3. Section A2
            SectionA2Dto? a2Dto = null;
            var a2Report = CreateSectionReport(SectionCode.A2);
            if (a2Entity == null)
            {
                AddMissingSectionError(a2Report);
            }
            else
            {
                a2Dto = new SectionA2Dto
                {
                    IsActualSameAsRegistered = a2Entity.IsActualSameAsRegistered,
                    RegisteredAddress = a2Entity.RegisteredAddress,
                    ActualPlaceOfBusiness = a2Entity.ActualPlaceOfBusiness,
                    AddressLine1 = a2Entity.AddressLine1,
                    AddressLine2 = a2Entity.AddressLine2,
                    City = a2Entity.City,
                    EmirateStateProvince = a2Entity.EmirateStateProvince,
                    Country = a2Entity.Country,
                    PostalCode = a2Entity.PostalCode,
                    POBox = a2Entity.POBox
                };
                AddFluentErrors(a2Report, new SectionA2Validator().Validate(a2Dto));
            }
            FinalizeSectionReport(a2Report);
            report.Sections.Add(a2Report);

            // 4. Section A3
            SectionA3Dto? a3Dto = null;
            var a3Report = CreateSectionReport(SectionCode.A3);
            if (a3Entity == null)
            {
                AddMissingSectionError(a3Report);
            }
            else
            {
                a3Dto = new SectionA3Dto
                {
                    SupplierLegalNameForEInvoicing = a3Entity.SupplierLegalNameForEInvoicing,
                    SellerTaxIdentifierTrn = a3Entity.SellerTaxIdentifierTrn,
                    SellerElectronicAddress = a3Entity.SellerElectronicAddress,
                    ElectronicAddressSchemeId = a3Entity.ElectronicAddressSchemeId,
                    LegalRegistrationIdentifier = a3Entity.LegalRegistrationIdentifier,
                    LegalRegistrationIdentifierType = a3Entity.LegalRegistrationIdentifierType,
                    CountryCode = a3Entity.CountryCode,
                    EmirateSubdivisionCode = a3Entity.EmirateSubdivisionCode,
                    PreferredEInvoicingContactEmail = a3Entity.PreferredEInvoicingContactEmail,
                    ErpAccountingSystemUsed = a3Entity.ErpAccountingSystemUsed,
                    EInvoicingServiceProvider = a3Entity.EInvoicingServiceProvider,
                    IsPeppolIdAvailable = a3Entity.IsPeppolIdAvailable,
                    PeppolIdEndpointDetails = a3Entity.PeppolIdEndpointDetails
                };
                AddFluentErrors(a3Report, new SectionA3Validator().Validate(a3Dto));
            }
            FinalizeSectionReport(a3Report);
            report.Sections.Add(a3Report);

            // 5. Section B (Representatives)
            var bReport = CreateSectionReport(SectionCode.B);
            if (bEntities.Count == 0)
            {
                AddMissingSectionError(bReport);
            }
            else
            {
                foreach (var mandatoryRole in MandatoryRoles)
                {
                    if (!bEntities.Any(r => r.RoleType == mandatoryRole))
                    {
                        bReport.Errors.Add(new SectionValidationErrorDto
                        {
                            Field = mandatoryRole.ToString(),
                            Message = $"Mandatory representative role '{mandatoryRole}' is missing."
                        });
                    }
                }

                var bDto = new SectionBDto
                {
                    Representatives = bEntities.Select(r => new RepresentativeDto
                    {
                        Id = r.Id,
                        RoleType = r.RoleType.ToString(),
                        Name = r.Name,
                        Email = r.Email,
                        Phone = r.Phone,
                        IsMandatory = r.IsMandatory || MandatoryRoles.Contains(r.RoleType)
                    }).ToList()
                };
                AddFluentErrors(bReport, new SectionBValidator().Validate(bDto));
            }
            FinalizeSectionReport(bReport);
            report.Sections.Add(bReport);

            // 6. Section C (Risk)
            SectionCDto? cDto = null;
            var cReport = CreateSectionReport(SectionCode.C);
            if (cEntity == null)
            {
                AddMissingSectionError(cReport);
            }
            else
            {
                cDto = new SectionCDto
                {
                    IsActualPlaceCompatible = cEntity.IsActualPlaceCompatible,
                    ActualPlaceCompatibleDetails = cEntity.ActualPlaceCompatibleDetails,
                    CanBeVerified = cEntity.CanBeVerified,
                    CanBeVerifiedDetails = cEntity.CanBeVerifiedDetails,
                    ChangedAddressMoreThanTwice = cEntity.ChangedAddressMoreThanTwice,
                    ChangedAddressDetails = cEntity.ChangedAddressDetails,
                    ChangedKeyEmployeesMoreThanTwice = cEntity.ChangedKeyEmployeesMoreThanTwice,
                    ChangedKeyEmployeesDetails = cEntity.ChangedKeyEmployeesDetails,
                    DisproportionateTransactions = cEntity.DisproportionateTransactions,
                    DisproportionateTransactionsDetails = cEntity.DisproportionateTransactionsDetails,
                    CommercialExplanation = cEntity.CommercialExplanation
                };
                AddFluentErrors(cReport, new SectionCValidator().Validate(cDto));
            }
            FinalizeSectionReport(cReport);
            report.Sections.Add(cReport);

            // 7. Section D (Business Profile)
            SectionDDto? dDto = null;
            var dReport = CreateSectionReport(SectionCode.D);
            if (dEntity == null)
            {
                AddMissingSectionError(dReport);
            }
            else
            {
                dDto = new SectionDDto
                {
                    NatureOfBusiness = dEntity.NatureOfBusiness,
                    MainProductsServices = dEntity.MainProductsServices,
                    MainBusinessActivities = dEntity.MainBusinessActivities,
                    ExpectedAnnualTransactionValue = dEntity.ExpectedAnnualTransactionValue,
                    ExpectedTransactionFrequency = dEntity.ExpectedTransactionFrequency,
                    CurrencyNormallyUsed = dEntity.CurrencyNormallyUsed,
                    MainCountriesOfOperation = dEntity.MainCountriesOfOperation,
                    ActsAsIntermediary = dEntity.ActsAsIntermediary,
                    IntermediaryCommercialReason = dEntity.IntermediaryCommercialReason,
                    UsesThirdPartyPaymentAccounts = dEntity.UsesThirdPartyPaymentAccounts,
                    ThirdPartyPaymentExplanation = dEntity.ThirdPartyPaymentExplanation
                };
                AddFluentErrors(dReport, new SectionDValidator().Validate(dDto));
            }
            FinalizeSectionReport(dReport);
            report.Sections.Add(dReport);

            // 8. Section E (Bank)
            SectionEDto? eDto = null;
            var eReport = CreateSectionReport(SectionCode.E);
            if (eEntity == null)
            {
                AddMissingSectionError(eReport);
            }
            else
            {
                eDto = new SectionEDto
                {
                    BankName = eEntity.BankName,
                    BankCountry = eEntity.BankCountry,
                    AccountHolderName = eEntity.AccountHolderName,
                    IBAN = eEntity.IBAN,
                    AccountNumber = eEntity.AccountNumber,
                    SwiftBic = eEntity.SwiftBic,
                    Currency = eEntity.Currency,
                    BelongsToSupplierForBusiness = eEntity.BelongsToSupplierForBusiness
                };
                AddFluentErrors(eReport, new SectionEValidator().Validate(eDto));
            }
            FinalizeSectionReport(eReport);
            report.Sections.Add(eReport);

            // 9. Section F (Enhanced Verification)
            SectionFDto? fDto = null;
            var fReport = CreateSectionReport(SectionCode.F);
            if (fEntity == null)
            {
                AddMissingSectionError(fReport);
            }
            else
            {
                fDto = new SectionFDto
                {
                    Threshold375kMet = fEntity.Threshold375kMet.ToString(),
                    UaeBankConfirmationAttached = fEntity.UaeBankConfirmationAttached.ToString(),
                    PublicWebsiteAvailable = fEntity.PublicWebsiteAvailable.ToString(),
                    ClientReferencesAvailable = fEntity.ClientReferencesAvailable.ToString(),
                    PublicInfoReviewed = fEntity.PublicInfoReviewed.ToString(),
                    AdverseInfoIdentified = fEntity.AdverseInfoIdentified.ToString()
                };
                AddFluentErrors(fReport, new SectionFValidator().Validate(fDto));
            }
            FinalizeSectionReport(fReport);
            report.Sections.Add(fReport);

            // 10. Section G (Documents)
            var gReport = CreateSectionReport(SectionCode.G);
            var docRequirements = await _requirementService.EvaluateRequirementsAsync(supplierId, cancellationToken);
            var uploadedByCode = gEntities
                .GroupBy(d => d.DocumentTypeCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.UploadedAt).First(), StringComparer.OrdinalIgnoreCase);

            foreach (var catalogItem in DocumentCatalog.Items)
            {
                bool isRequired = docRequirements.TryGetValue(catalogItem.Code, out var req)
                    ? req
                    : catalogItem.DefaultRequirement == RequirementStatus.Required;

                if (isRequired && !uploadedByCode.ContainsKey(catalogItem.Code))
                {
                    report.MissingDocuments.Add(new MissingDocumentDto
                    {
                        Code = catalogItem.Code,
                        Title = catalogItem.Title
                    });
                    gReport.Errors.Add(new SectionValidationErrorDto
                    {
                        Field = catalogItem.Code,
                        Message = $"{catalogItem.Title} is required."
                    });
                }
            }
            FinalizeSectionReport(gReport);
            report.Sections.Add(gReport);

            // 11. Section H (Declaration + Signature + Company Stamp)
            var hReport = CreateSectionReport(SectionCode.H);
            if (hEntity == null)
            {
                AddMissingSectionError(hReport);
                hReport.Errors.Add(new SectionValidationErrorDto
                {
                    Field = "signature",
                    Message = "Authorised signature is required."
                });
                if (RequireCompanyStamp)
                {
                    hReport.Errors.Add(new SectionValidationErrorDto
                    {
                        Field = "companyStamp",
                        Message = "Company stamp is required."
                    });
                }
            }
            else
            {
                var hDto = new SectionHDto
                {
                    ConfirmTrueAccurate = hEntity.ConfirmTrueAccurate,
                    UndertakeNotifyChanges = hEntity.UndertakeNotifyChanges,
                    UnderstandComplianceUse = hEntity.UnderstandComplianceUse,
                    AuthorisedSignatoryName = hEntity.AuthorisedSignatoryName,
                    Designation = hEntity.Designation,
                    DeclarationDate = hEntity.DeclarationDate == default ? null : hEntity.DeclarationDate
                };
                AddFluentErrors(hReport, new SectionHValidator().Validate(hDto));

                if (string.IsNullOrWhiteSpace(hEntity.SignatureFilePath))
                {
                    hReport.Errors.Add(new SectionValidationErrorDto
                    {
                        Field = "signature",
                        Message = "Authorised signature is required."
                    });
                }

                if (RequireCompanyStamp && string.IsNullOrWhiteSpace(hEntity.CompanyStampFilePath))
                {
                    hReport.Errors.Add(new SectionValidationErrorDto
                    {
                        Field = "companyStamp",
                        Message = "Company stamp is required."
                    });
                }
            }
            FinalizeSectionReport(hReport);
            report.Sections.Add(hReport);

            // Cross-section validation in submission mode
            var uploadedCodes = uploadedByCode.Keys.ToList();
            var crossResult = CrossSectionValidator.Validate(
                a1Dto, a3Dto, dDto, eDto, fDto, uploadedCodes, isSubmission: true);

            report.CrossSectionErrors = crossResult.Errors;
            report.Warnings = crossResult.Warnings;

            bool statusEligible = supplier.OverallStatus is
                OverallStatus.Draft or
                OverallStatus.FormCompleted or
                OverallStatus.AdditionalInformationRequired;

            report.CanSubmit =
                statusEligible &&
                report.Sections.All(s => s.IsComplete) &&
                report.MissingDocuments.Count == 0 &&
                report.CrossSectionErrors.Count == 0;

            return report;
        }

        public async Task<SubmitFormResponseDto> SubmitAsync(
            int supplierId,
            CancellationToken cancellationToken = default)
        {
            var semaphore = SupplierLocks.GetOrAdd(supplierId, _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                var isRelational = _context.Database.IsRelational();
                await using var tx = isRelational
                    ? await _context.Database.BeginTransactionAsync(cancellationToken)
                    : null;

                var supplier = await _context.Suppliers
                    .Include(s => s.SectionStatuses)
                    .Include(s => s.HeaderInformation)
                    .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                    ?? throw new KeyNotFoundException("Supplier not found.");

                if (supplier.OverallStatus is OverallStatus.Approved)
                {
                    throw new InvalidSubmissionStateException("ALREADY_SUBMITTED", "Your form has been approved and can no longer be modified.");
                }

                if (supplier.OverallStatus is OverallStatus.Rejected)
                {
                    throw new InvalidSubmissionStateException("INVALID_STATE", "Form has been rejected and cannot be submitted.");
                }

                // Prevent accidental rapid double-click submissions when no section has been edited since submission
                if (supplier.OverallStatus is OverallStatus.FormSubmitted &&
                    supplier.SubmittedAt.HasValue &&
                    (DateTime.UtcNow - supplier.SubmittedAt.Value) < TimeSpan.FromSeconds(5) &&
                    !supplier.SectionStatuses.Any(s => s.LastSavedAt.HasValue && s.LastSavedAt.Value > supplier.SubmittedAt.Value))
                {
                    throw new InvalidSubmissionStateException("ALREADY_SUBMITTED", "Your form was just submitted.");
                }

                var report = await ValidateForSubmissionAsync(supplierId, cancellationToken);
                if (!report.CanSubmit)
                {
                    throw new SubmissionValidationException(report);
                }

                var now = DateTime.UtcNow;
                var previousStatus = supplier.OverallStatus;
                var action = previousStatus is OverallStatus.AdditionalInformationRequired
                    or OverallStatus.FormSubmitted
                    or OverallStatus.UnderAdminReview
                    ? "FormResubmitted"
                    : "FormSubmitted";

                var priorCount = await _context.SupplierSubmissionHistory
                    .CountAsync(h => h.SupplierId == supplierId &&
                                     (h.Action == "FormSubmitted" || h.Action == "FormResubmitted"),
                                cancellationToken);

                int version = priorCount + 1;
                string submissionReference = $"KYC-{now:yyyyMMdd}-{supplier.SupplierCode}-{version:D3}";

                supplier.OverallStatus = OverallStatus.FormSubmitted;
                supplier.SubmittedAt = now;
                supplier.UpdatedAt = now;

                if (supplier.HeaderInformation != null)
                {
                    supplier.HeaderInformation.DateSubmitted = now;
                    supplier.HeaderInformation.UpdatedAt = now;
                }

                foreach (var code in FormProgressService.OrderedSectionCodes)
                {
                    var row = supplier.SectionStatuses.FirstOrDefault(s => s.SectionCode == code);
                    if (row == null)
                    {
                        supplier.SectionStatuses.Add(new SupplierSectionStatus
                        {
                            SupplierId = supplierId,
                            SectionCode = code,
                            Status = SectionStatus.Completed,
                            LastSavedAt = now
                        });
                    }
                    else
                    {
                        row.Status = SectionStatus.Completed;
                        row.LastSavedAt ??= now;
                    }
                }

                _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
                {
                    SupplierId = supplierId,
                    Action = action,
                    PreviousStatus = previousStatus.ToString(),
                    NewStatus = OverallStatus.FormSubmitted.ToString(),
                    Remarks = submissionReference,
                    PerformedByRole = "Supplier",
                    PerformedByUserId = supplierId,
                    CreatedAt = now
                });

                var snapshotJson = await BuildImmutableSnapshotJsonAsync(supplierId, submissionReference, version, now, cancellationToken);
                var snapshotHash = ComputeSha256Hex(snapshotJson);

                await _context.SaveChangesAsync(cancellationToken);
                await _snapshotStore.SaveSnapshotAsync(
                    supplierId, version, submissionReference, now, snapshotJson, snapshotHash, cancellationToken);

                if (tx != null)
                {
                    await tx.CommitAsync(cancellationToken);
                }

                return new SubmitFormResponseDto
                {
                    SubmissionReference = submissionReference,
                    SubmittedAt = now,
                    Status = OverallStatus.FormSubmitted.ToString()
                };
            }
            finally
            {
                semaphore.Release();
            }
        }

        private async Task<string> BuildImmutableSnapshotJsonAsync(
            int supplierId,
            string submissionReference,
            int version,
            DateTime submittedAt,
            CancellationToken cancellationToken)
        {
            var header = await _context.SupplierHeaderInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var a1 = await _context.SupplierLegalInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var a2 = await _context.SupplierAddressInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var a3 = await _context.SupplierEInvoiceInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var reps = await _context.SupplierRepresentatives.AsNoTracking().Where(x => x.SupplierId == supplierId).OrderBy(x => x.RoleType).ToListAsync(cancellationToken);
            var risk = await _context.SupplierRiskInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var biz = await _context.SupplierBusinessProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var bank = await _context.SupplierBankInformation.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var enhanced = await _context.SupplierEnhancedVerification.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);
            var docs = await _context.SupplierDocuments.AsNoTracking().Where(x => x.SupplierId == supplierId).OrderBy(x => x.DocumentTypeCode).ToListAsync(cancellationToken);
            var decl = await _context.SupplierDeclarations.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);

            // Excludes Section I, excludes file bytes, and excludes disk paths (StoredFilePath, SignatureFilePath, CompanyStampFilePath)
            var payload = new
            {
                submissionReference,
                version,
                submittedAt,
                header = header == null ? null : new
                {
                    header.SupplierName,
                    DateSubmitted = submittedAt,
                    header.RecipientCustomer,
                    header.SupplierReferenceCode
                },
                sectionA1 = a1 == null ? null : new
                {
                    a1.LegalName,
                    a1.TradingName,
                    a1.LegalForm,
                    a1.CountryOfIncorporation,
                    a1.TradeLicenceNumber,
                    a1.LicenceIssuingAuthority,
                    a1.LicenceIssueDate,
                    a1.LicenceExpiryDate,
                    a1.CertificateOfIncorporationNumber,
                    a1.CorporateTaxNumber,
                    a1.IsVatRegistered,
                    a1.VatRegistrationNumber,
                    a1.Website,
                    a1.MainTelephoneNumber,
                    a1.GeneralEmailAddress
                },
                sectionA2 = a2 == null ? null : new
                {
                    a2.IsActualSameAsRegistered,
                    a2.RegisteredAddress,
                    a2.ActualPlaceOfBusiness,
                    a2.AddressLine1,
                    a2.AddressLine2,
                    a2.City,
                    a2.EmirateStateProvince,
                    a2.Country,
                    a2.PostalCode,
                    a2.POBox
                },
                sectionA3 = a3 == null ? null : new
                {
                    a3.SupplierLegalNameForEInvoicing,
                    a3.SellerTaxIdentifierTrn,
                    a3.SellerElectronicAddress,
                    a3.ElectronicAddressSchemeId,
                    a3.LegalRegistrationIdentifier,
                    a3.LegalRegistrationIdentifierType,
                    a3.CountryCode,
                    a3.EmirateSubdivisionCode,
                    a3.PreferredEInvoicingContactEmail,
                    a3.ErpAccountingSystemUsed,
                    a3.EInvoicingServiceProvider,
                    a3.IsPeppolIdAvailable,
                    a3.PeppolIdEndpointDetails
                },
                sectionB = reps.Select(r => new
                {
                    RoleType = r.RoleType.ToString(),
                    r.Name,
                    r.Email,
                    r.Phone,
                    r.IsMandatory
                }).ToList(),
                sectionC = risk == null ? null : new
                {
                    risk.IsActualPlaceCompatible,
                    risk.ActualPlaceCompatibleDetails,
                    risk.CanBeVerified,
                    risk.CanBeVerifiedDetails,
                    risk.ChangedAddressMoreThanTwice,
                    risk.ChangedAddressDetails,
                    risk.ChangedKeyEmployeesMoreThanTwice,
                    risk.ChangedKeyEmployeesDetails,
                    risk.DisproportionateTransactions,
                    risk.DisproportionateTransactionsDetails,
                    risk.CommercialExplanation
                },
                sectionD = biz == null ? null : new
                {
                    biz.NatureOfBusiness,
                    biz.MainProductsServices,
                    biz.MainBusinessActivities,
                    biz.ExpectedAnnualTransactionValue,
                    biz.ExpectedTransactionFrequency,
                    biz.CurrencyNormallyUsed,
                    biz.MainCountriesOfOperation,
                    biz.ActsAsIntermediary,
                    biz.IntermediaryCommercialReason,
                    biz.UsesThirdPartyPaymentAccounts,
                    biz.ThirdPartyPaymentExplanation
                },
                sectionE = bank == null ? null : new
                {
                    bank.BankName,
                    bank.BankCountry,
                    bank.AccountHolderName,
                    bank.IBAN,
                    bank.AccountNumber,
                    bank.SwiftBic,
                    bank.Currency,
                    bank.BelongsToSupplierForBusiness
                },
                sectionF = enhanced == null ? null : new
                {
                    Threshold375kMet = enhanced.Threshold375kMet.ToString(),
                    UaeBankConfirmationAttached = enhanced.UaeBankConfirmationAttached.ToString(),
                    PublicWebsiteAvailable = enhanced.PublicWebsiteAvailable.ToString(),
                    ClientReferencesAvailable = enhanced.ClientReferencesAvailable.ToString(),
                    PublicInfoReviewed = enhanced.PublicInfoReviewed.ToString(),
                    AdverseInfoIdentified = enhanced.AdverseInfoIdentified.ToString()
                },
                sectionG = docs.Select(d => new
                {
                    DocumentId = d.Id,
                    d.DocumentTypeCode,
                    OriginalFileName = d.FileName,
                    d.ContentType,
                    d.FileSizeBytes,
                    UploadStatus = d.UploadStatus.ToString(),
                    d.UploadedAt
                }).ToList(),
                sectionH = decl == null ? null : new
                {
                    decl.ConfirmTrueAccurate,
                    decl.UndertakeNotifyChanges,
                    decl.UnderstandComplianceUse,
                    decl.AuthorisedSignatoryName,
                    decl.Designation,
                    decl.DeclarationDate,
                    HasSignature = !string.IsNullOrWhiteSpace(decl.SignatureFilePath),
                    HasCompanyStamp = !string.IsNullOrWhiteSpace(decl.CompanyStampFilePath)
                }
            };

            return JsonSerializer.Serialize(payload, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
        }

        private static string ComputeSha256Hex(string input)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        private static SectionSubmissionReportDto CreateSectionReport(string code) =>
            new()
            {
                SectionCode = code,
                Title = FormProgressService.SectionTitles.TryGetValue(code, out var title) ? title : code,
                IsComplete = false,
                Errors = new List<SectionValidationErrorDto>()
            };

        private static void AddMissingSectionError(SectionSubmissionReportDto sectionReport)
        {
            sectionReport.Errors.Add(new SectionValidationErrorDto
            {
                Field = "section",
                Message = $"{sectionReport.Title} has not been completed and saved."
            });
        }

        private static void AddFluentErrors(SectionSubmissionReportDto sectionReport, ValidationResult validationResult)
        {
            if (validationResult.IsValid) return;
            foreach (var failure in validationResult.Errors)
            {
                sectionReport.Errors.Add(new SectionValidationErrorDto
                {
                    Field = ToCamelCase(failure.PropertyName),
                    Message = failure.ErrorMessage
                });
            }
        }

        private static void FinalizeSectionReport(SectionSubmissionReportDto sectionReport)
        {
            sectionReport.IsComplete = sectionReport.Errors.Count == 0;
        }

        private static string ToCamelCase(string str)
        {
            if (string.IsNullOrEmpty(str)) return "field";
            return char.ToLowerInvariant(str[0]) + str[1..];
        }
    }
}
