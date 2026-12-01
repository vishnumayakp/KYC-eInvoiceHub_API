using FluentValidation;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Validation;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.Business.Services.Sections
{
    public class HeaderSectionService : BaseSectionService<SupplierHeaderInformation, HeaderSectionDto>
    {
        public HeaderSectionService(AppDbContext context, IValidator<HeaderSectionDto> validator)
            : base(context, validator, SectionCode.HEADER)
        {
        }

        protected override Task<SupplierHeaderInformation?> GetEntityAsync(int supplierId, CancellationToken cancellationToken) =>
            _context.SupplierHeaderInformation.FirstOrDefaultAsync(h => h.SupplierId == supplierId, cancellationToken);

        protected override HeaderSectionDto CreateDefaultDto(Supplier supplier) =>
            new()
            {
                SupplierName = string.IsNullOrWhiteSpace(supplier.Username) ? string.Empty : supplier.Username,
                RecipientCustomer = "Safari Hypermarket LLC",
                SupplierReferenceCode = supplier.SupplierCode,
                UpdatedAt = null
            };

        protected override HeaderSectionDto MapToDto(SupplierHeaderInformation entity) =>
            new()
            {
                SupplierName = entity.SupplierName ?? string.Empty,
                DateSubmitted = entity.DateSubmitted,
                RecipientCustomer = "Safari Hypermarket LLC",
                SupplierReferenceCode = entity.SupplierReferenceCode,
                UpdatedAt = entity.UpdatedAt
            };

        protected override SupplierHeaderInformation CreateNewEntity(int supplierId, HeaderSectionDto dto) =>
            new()
            {
                SupplierId = supplierId,
                SupplierName = dto.SupplierName.Trim(),
                RecipientCustomer = "Safari Hypermarket LLC",
                SupplierReferenceCode = NullIfWhiteSpace(dto.SupplierReferenceCode)
            };

        protected override void MapToEntity(HeaderSectionDto dto, SupplierHeaderInformation entity)
        {
            entity.SupplierName = dto.SupplierName.Trim();
            entity.SupplierReferenceCode = NullIfWhiteSpace(dto.SupplierReferenceCode);
        }
    }

    public class SectionA1Service : BaseSectionService<SupplierLegalInformation, SectionA1Dto>
    {
        public SectionA1Service(AppDbContext context, IValidator<SectionA1Dto> validator)
            : base(context, validator, SectionCode.A1)
        {
        }

        protected override Task<SupplierLegalInformation?> GetEntityAsync(int supplierId, CancellationToken cancellationToken) =>
            _context.SupplierLegalInformation.FirstOrDefaultAsync(a => a.SupplierId == supplierId, cancellationToken);

        protected override SectionA1Dto CreateDefaultDto(Supplier supplier) =>
            new()
            {
                LegalName = string.IsNullOrWhiteSpace(supplier.Username) ? string.Empty : supplier.Username,
                GeneralEmailAddress = supplier.Email ?? string.Empty,
                CountryOfIncorporation = "AE",
                UpdatedAt = null
            };

        protected override SectionA1Dto MapToDto(SupplierLegalInformation entity) =>
            new()
            {
                LegalName = entity.LegalName,
                TradingNameDiffers = !string.IsNullOrWhiteSpace(entity.TradingName),
                TradingName = entity.TradingName,
                LegalForm = entity.LegalForm,
                CountryOfIncorporation = entity.CountryOfIncorporation,
                TradeLicenceNumber = entity.TradeLicenceNumber,
                LicenceIssuingAuthority = entity.LicenceIssuingAuthority,
                LicenceIssueDate = entity.LicenceIssueDate,
                LicenceExpiryDate = entity.LicenceExpiryDate,
                CertificateOfIncorporationNumber = entity.CertificateOfIncorporationNumber,
                CorporateTaxNumber = entity.CorporateTaxNumber,
                IsVatRegistered = entity.IsVatRegistered,
                VatRegistrationNumber = entity.VatRegistrationNumber,
                Website = entity.Website,
                MainTelephoneNumber = entity.MainTelephoneNumber,
                GeneralEmailAddress = entity.GeneralEmailAddress,
                UpdatedAt = entity.UpdatedAt
            };

        protected override SupplierLegalInformation CreateNewEntity(int supplierId, SectionA1Dto dto) =>
            new()
            {
                SupplierId = supplierId,
                LegalName = dto.LegalName.Trim(),
                TradingName = dto.TradingNameDiffers ? NullIfWhiteSpace(dto.TradingName) : null,
                LegalForm = dto.LegalForm.Trim(),
                CountryOfIncorporation = dto.CountryOfIncorporation.Trim(),
                TradeLicenceNumber = dto.TradeLicenceNumber.Trim(),
                LicenceIssuingAuthority = dto.LicenceIssuingAuthority.Trim(),
                LicenceIssueDate = dto.LicenceIssueDate,
                LicenceExpiryDate = dto.LicenceExpiryDate,
                CertificateOfIncorporationNumber = NullIfWhiteSpace(dto.CertificateOfIncorporationNumber),
                CorporateTaxNumber = dto.CorporateTaxNumber.Trim(),
                IsVatRegistered = dto.IsVatRegistered,
                VatRegistrationNumber = dto.IsVatRegistered ? NullIfWhiteSpace(dto.VatRegistrationNumber) : null,
                Website = dto.Website.Trim(),
                MainTelephoneNumber = ValidationRules.NormalizePhone(dto.MainTelephoneNumber),
                GeneralEmailAddress = ValidationRules.NormalizeEmail(dto.GeneralEmailAddress)
            };

        protected override void MapToEntity(SectionA1Dto dto, SupplierLegalInformation entity)
        {
            entity.LegalName = dto.LegalName.Trim();
            entity.TradingName = dto.TradingNameDiffers ? NullIfWhiteSpace(dto.TradingName) : null;
            entity.LegalForm = dto.LegalForm.Trim();
            entity.CountryOfIncorporation = dto.CountryOfIncorporation.Trim();
            entity.TradeLicenceNumber = dto.TradeLicenceNumber.Trim();
            entity.LicenceIssuingAuthority = dto.LicenceIssuingAuthority.Trim();
            entity.LicenceIssueDate = dto.LicenceIssueDate;
            entity.LicenceExpiryDate = dto.LicenceExpiryDate;
            entity.CertificateOfIncorporationNumber = NullIfWhiteSpace(dto.CertificateOfIncorporationNumber);
            entity.CorporateTaxNumber = dto.CorporateTaxNumber.Trim();
            entity.IsVatRegistered = dto.IsVatRegistered;
            entity.VatRegistrationNumber = dto.IsVatRegistered ? NullIfWhiteSpace(dto.VatRegistrationNumber) : null;
            entity.Website = dto.Website.Trim();
            entity.MainTelephoneNumber = ValidationRules.NormalizePhone(dto.MainTelephoneNumber);
            entity.GeneralEmailAddress = ValidationRules.NormalizeEmail(dto.GeneralEmailAddress);
        }

        protected override async Task<Dictionary<string, string[]>> GetWarningsAsync(int supplierId, SectionA1Dto savedDto, CancellationToken cancellationToken)
        {
            var a3Entity = await _context.SupplierEInvoiceInformation
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.SupplierId == supplierId, cancellationToken);

            if (a3Entity == null) return new Dictionary<string, string[]>();

            var a3Dto = new SectionA3Dto
            {
                SupplierLegalNameForEInvoicing = a3Entity.SupplierLegalNameForEInvoicing,
                SellerTaxIdentifierTrn = a3Entity.SellerTaxIdentifierTrn
            };

            var cross = CrossSectionValidator.Validate(savedDto, a3Dto, null, null, null, Array.Empty<string>(), isSubmission: false);
            return cross.Warnings
                .GroupBy(w => char.ToLowerInvariant(w.FieldName[0]) + w.FieldName[1..])
                .ToDictionary(g => g.Key, g => g.Select(w => w.Message).ToArray());
        }
    }

    public class SectionA2Service : BaseSectionService<SupplierAddressInformation, SectionA2Dto>
    {
        public SectionA2Service(AppDbContext context, IValidator<SectionA2Dto> validator)
            : base(context, validator, SectionCode.A2)
        {
        }

        protected override Task<SupplierAddressInformation?> GetEntityAsync(int supplierId, CancellationToken cancellationToken) =>
            _context.SupplierAddressInformation.FirstOrDefaultAsync(a => a.SupplierId == supplierId, cancellationToken);

        protected override SectionA2Dto CreateDefaultDto(Supplier supplier) =>
            new()
            {
                Country = "United Arab Emirates",
                IsActualSameAsRegistered = true,
                UpdatedAt = null
            };

        protected override SectionA2Dto MapToDto(SupplierAddressInformation entity) =>
            new()
            {
                IsActualSameAsRegistered = entity.IsActualSameAsRegistered,
                RegisteredAddress = entity.RegisteredAddress,
                ActualPlaceOfBusiness = entity.ActualPlaceOfBusiness,
                AddressLine1 = entity.AddressLine1,
                AddressLine2 = entity.AddressLine2,
                City = entity.City,
                EmirateStateProvince = entity.EmirateStateProvince,
                Country = entity.Country,
                PostalCode = entity.PostalCode,
                POBox = entity.POBox,
                UpdatedAt = entity.UpdatedAt
            };

        protected override SupplierAddressInformation CreateNewEntity(int supplierId, SectionA2Dto dto) =>
            new()
            {
                SupplierId = supplierId,
                IsActualSameAsRegistered = dto.IsActualSameAsRegistered,
                RegisteredAddress = dto.RegisteredAddress.Trim(),
                ActualPlaceOfBusiness = dto.IsActualSameAsRegistered ? dto.RegisteredAddress.Trim() : dto.ActualPlaceOfBusiness.Trim(),
                AddressLine1 = dto.AddressLine1.Trim(),
                AddressLine2 = NullIfWhiteSpace(dto.AddressLine2),
                City = dto.City.Trim(),
                EmirateStateProvince = dto.EmirateStateProvince.Trim(),
                Country = dto.Country.Trim(),
                PostalCode = NullIfWhiteSpace(dto.PostalCode),
                POBox = NullIfWhiteSpace(dto.POBox)
            };

        protected override void MapToEntity(SectionA2Dto dto, SupplierAddressInformation entity)
        {
            entity.IsActualSameAsRegistered = dto.IsActualSameAsRegistered;
            entity.RegisteredAddress = dto.RegisteredAddress.Trim();
            entity.ActualPlaceOfBusiness = dto.IsActualSameAsRegistered ? dto.RegisteredAddress.Trim() : dto.ActualPlaceOfBusiness.Trim();
            entity.AddressLine1 = dto.AddressLine1.Trim();
            entity.AddressLine2 = NullIfWhiteSpace(dto.AddressLine2);
            entity.City = dto.City.Trim();
            entity.EmirateStateProvince = dto.EmirateStateProvince.Trim();
            entity.Country = dto.Country.Trim();
            entity.PostalCode = NullIfWhiteSpace(dto.PostalCode);
            entity.POBox = NullIfWhiteSpace(dto.POBox);
        }
    }

    public class SectionA3Service : BaseSectionService<SupplierEInvoiceInformation, SectionA3Dto>
    {
        public SectionA3Service(AppDbContext context, IValidator<SectionA3Dto> validator)
            : base(context, validator, SectionCode.A3)
        {
        }

        protected override Task<SupplierEInvoiceInformation?> GetEntityAsync(int supplierId, CancellationToken cancellationToken) =>
            _context.SupplierEInvoiceInformation.FirstOrDefaultAsync(a => a.SupplierId == supplierId, cancellationToken);

        protected override SectionA3Dto CreateDefaultDto(Supplier supplier) =>
            new()
            {
                CountryCode = "AE",
                LegalRegistrationIdentifierType = "CRN",
                PreferredEInvoicingContactEmail = supplier.Email ?? string.Empty,
                UpdatedAt = null
            };

        protected override SectionA3Dto MapToDto(SupplierEInvoiceInformation entity) =>
            new()
            {
                SupplierLegalNameForEInvoicing = entity.SupplierLegalNameForEInvoicing,
                SellerTaxIdentifierTrn = entity.SellerTaxIdentifierTrn,
                SellerElectronicAddress = entity.SellerElectronicAddress,
                ElectronicAddressSchemeId = entity.ElectronicAddressSchemeId,
                LegalRegistrationIdentifier = entity.LegalRegistrationIdentifier,
                LegalRegistrationIdentifierType = entity.LegalRegistrationIdentifierType,
                CountryCode = entity.CountryCode,
                EmirateSubdivisionCode = entity.EmirateSubdivisionCode,
                PreferredEInvoicingContactEmail = entity.PreferredEInvoicingContactEmail,
                ErpAccountingSystemUsed = entity.ErpAccountingSystemUsed,
                EInvoicingServiceProvider = entity.EInvoicingServiceProvider,
                IsPeppolIdAvailable = entity.IsPeppolIdAvailable,
                PeppolIdEndpointDetails = entity.PeppolIdEndpointDetails,
                UpdatedAt = entity.UpdatedAt
            };

        protected override SupplierEInvoiceInformation CreateNewEntity(int supplierId, SectionA3Dto dto) =>
            new()
            {
                SupplierId = supplierId,
                SupplierLegalNameForEInvoicing = dto.SupplierLegalNameForEInvoicing.Trim(),
                SellerTaxIdentifierTrn = NullIfWhiteSpace(dto.SellerTaxIdentifierTrn),
                SellerElectronicAddress = NullIfWhiteSpace(dto.SellerElectronicAddress),
                ElectronicAddressSchemeId = !string.IsNullOrWhiteSpace(dto.SellerElectronicAddress) ? NullIfWhiteSpace(dto.ElectronicAddressSchemeId) : null,
                LegalRegistrationIdentifier = dto.LegalRegistrationIdentifier.Trim(),
                LegalRegistrationIdentifierType = dto.LegalRegistrationIdentifierType.Trim(),
                CountryCode = dto.CountryCode.Trim().ToUpperInvariant(),
                EmirateSubdivisionCode = NullIfWhiteSpace(dto.EmirateSubdivisionCode),
                PreferredEInvoicingContactEmail = ValidationRules.NormalizeEmail(dto.PreferredEInvoicingContactEmail),
                ErpAccountingSystemUsed = NullIfWhiteSpace(dto.ErpAccountingSystemUsed),
                EInvoicingServiceProvider = NullIfWhiteSpace(dto.EInvoicingServiceProvider),
                IsPeppolIdAvailable = dto.IsPeppolIdAvailable,
                PeppolIdEndpointDetails = dto.IsPeppolIdAvailable ? NullIfWhiteSpace(dto.PeppolIdEndpointDetails) : null
            };

        protected override void MapToEntity(SectionA3Dto dto, SupplierEInvoiceInformation entity)
        {
            entity.SupplierLegalNameForEInvoicing = dto.SupplierLegalNameForEInvoicing.Trim();
            entity.SellerTaxIdentifierTrn = NullIfWhiteSpace(dto.SellerTaxIdentifierTrn);
            entity.SellerElectronicAddress = NullIfWhiteSpace(dto.SellerElectronicAddress);
            entity.ElectronicAddressSchemeId = !string.IsNullOrWhiteSpace(dto.SellerElectronicAddress) ? NullIfWhiteSpace(dto.ElectronicAddressSchemeId) : null;
            entity.LegalRegistrationIdentifier = dto.LegalRegistrationIdentifier.Trim();
            entity.LegalRegistrationIdentifierType = dto.LegalRegistrationIdentifierType.Trim();
            entity.CountryCode = dto.CountryCode.Trim().ToUpperInvariant();
            entity.EmirateSubdivisionCode = NullIfWhiteSpace(dto.EmirateSubdivisionCode);
            entity.PreferredEInvoicingContactEmail = ValidationRules.NormalizeEmail(dto.PreferredEInvoicingContactEmail);
            entity.ErpAccountingSystemUsed = NullIfWhiteSpace(dto.ErpAccountingSystemUsed);
            entity.EInvoicingServiceProvider = NullIfWhiteSpace(dto.EInvoicingServiceProvider);
            entity.IsPeppolIdAvailable = dto.IsPeppolIdAvailable;
            entity.PeppolIdEndpointDetails = dto.IsPeppolIdAvailable ? NullIfWhiteSpace(dto.PeppolIdEndpointDetails) : null;
        }

        protected override async Task<Dictionary<string, string[]>> GetWarningsAsync(int supplierId, SectionA3Dto savedDto, CancellationToken cancellationToken)
        {
            var a1Entity = await _context.SupplierLegalInformation
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.SupplierId == supplierId, cancellationToken);

            if (a1Entity == null) return new Dictionary<string, string[]>();

            var a1Dto = new SectionA1Dto
            {
                LegalName = a1Entity.LegalName,
                IsVatRegistered = a1Entity.IsVatRegistered,
                VatRegistrationNumber = a1Entity.VatRegistrationNumber
            };

            var cross = CrossSectionValidator.Validate(a1Dto, savedDto, null, null, null, Array.Empty<string>(), isSubmission: false);
            return cross.Warnings
                .GroupBy(w => char.ToLowerInvariant(w.FieldName[0]) + w.FieldName[1..])
                .ToDictionary(g => g.Key, g => g.Select(w => w.Message).ToArray());
        }
    }

    // ── Section B: Authorised Representatives (1:N) ──────────────────────────
    public class SectionBService : ISectionService<SectionBDto>
    {
        private readonly AppDbContext _context;
        private readonly IValidator<SectionBDto> _validator;

        private static readonly (RepresentativeRole Role, bool IsMandatory)[] DefaultRoles =
        {
            (RepresentativeRole.CompanyHeadCeo, true),
            (RepresentativeRole.SalesManager, true),
            (RepresentativeRole.SalesSupervisor, true),
            (RepresentativeRole.SalesMan, true),
            (RepresentativeRole.PoPurchase, false),
            (RepresentativeRole.AccountsDepartment, false)
        };

        public SectionBService(AppDbContext context, IValidator<SectionBDto> validator)
        {
            _context = context;
            _validator = validator;
        }

        public async Task<SectionBDto> GetAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            var exists = await _context.Suppliers.AsNoTracking().AnyAsync(s => s.SupplierId == supplierId, cancellationToken);
            if (!exists) throw new KeyNotFoundException("Supplier not found.");

            var rows = await _context.SupplierRepresentatives
                .AsNoTracking()
                .Where(r => r.SupplierId == supplierId)
                .OrderBy(r => r.RoleType)
                .ToListAsync(cancellationToken);

            if (rows.Count == 0)
            {
                return new SectionBDto
                {
                    UpdatedAt = null,
                    Representatives = DefaultRoles.Select(d => new RepresentativeDto
                    {
                        RoleType = d.Role.ToString(),
                        IsMandatory = d.IsMandatory,
                        Name = string.Empty,
                        Email = string.Empty,
                        Phone = string.Empty
                    }).ToList()
                };
            }

            return new SectionBDto
            {
                UpdatedAt = rows.Max(r => (DateTime?)r.UpdatedAt),
                Representatives = rows.Select(r => new RepresentativeDto
                {
                    Id = r.Id,
                    RoleType = r.RoleType.ToString(),
                    Name = r.Name,
                    Email = r.Email,
                    Phone = r.Phone,
                    IsMandatory = r.IsMandatory
                }).ToList()
            };
        }

        public async Task<SectionBDto> SaveAsync(int supplierId, SectionBDto dto, CancellationToken cancellationToken = default)
        {
            var overallStatus = await _context.Suppliers
                .AsNoTracking()
                .Where(s => s.SupplierId == supplierId)
                .Select(s => s.OverallStatus)
                .FirstOrDefaultAsync(cancellationToken);

            if (overallStatus is OverallStatus.FormSubmitted or OverallStatus.UnderAdminReview or OverallStatus.Approved or OverallStatus.Rejected)
                throw new FormLockedException();

            var validationResult = await _validator.ValidateAsync(dto, cancellationToken);
            if (!validationResult.IsValid)
                throw new ValidationException(validationResult.Errors);

            var supplier = await _context.Suppliers
                .Include(s => s.SectionStatuses)
                .Include(s => s.Representatives)
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var now = DateTime.UtcNow;

            if (supplier.Representatives.Count > 0 && dto.UpdatedAt.HasValue)
            {
                var currentUpdatedAt = supplier.Representatives.Max(r => r.UpdatedAt);
                if (Math.Abs((dto.UpdatedAt.Value - currentUpdatedAt).TotalSeconds) > 1.0)
                    throw new ConcurrencyException();
            }

            _context.SupplierRepresentatives.RemoveRange(supplier.Representatives);

            foreach (var rep in dto.Representatives)
            {
                if (!Enum.TryParse<RepresentativeRole>(rep.RoleType, ignoreCase: true, out var parsedRole))
                    parsedRole = RepresentativeRole.CompanyHeadCeo;

                var isMandatoryRole = DefaultRoles.Any(d => d.Role == parsedRole && d.IsMandatory) || rep.IsMandatory;

                _context.SupplierRepresentatives.Add(new SupplierRepresentative
                {
                    SupplierId = supplierId,
                    RoleType = parsedRole,
                    Name = string.IsNullOrWhiteSpace(rep.Name) ? null : rep.Name.Trim(),
                    Email = string.IsNullOrWhiteSpace(rep.Email) ? null : ValidationRules.NormalizeEmail(rep.Email),
                    Phone = string.IsNullOrWhiteSpace(rep.Phone) ? null : ValidationRules.NormalizePhone(rep.Phone),
                    IsMandatory = isMandatoryRole,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }

            var statusRow = supplier.SectionStatuses.FirstOrDefault(s => s.SectionCode == SectionCode.B);
            if (statusRow == null)
            {
                supplier.SectionStatuses.Add(new SupplierSectionStatus
                {
                    SupplierId = supplierId,
                    SectionCode = SectionCode.B,
                    Status = SectionStatus.Completed,
                    LastSavedAt = now
                });
            }
            else
            {
                statusRow.Status = SectionStatus.Completed;
                statusRow.LastSavedAt = now;
            }

            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplierId,
                Action = "SectionSaved",
                PreviousStatus = supplier.OverallStatus.ToString(),
                NewStatus = supplier.OverallStatus.ToString(),
                Remarks = SectionCode.B,
                PerformedByRole = "Supplier",
                PerformedByUserId = supplierId,
                CreatedAt = now
            });

            await _context.SaveChangesAsync(cancellationToken);
            return await GetAsync(supplierId, cancellationToken);
        }
    }

    // ── Section C: Risk Information ──────────────────────────────────────────
    public class SectionCService : BaseSectionService<SupplierRiskInformation, SectionCDto>
    {
        public SectionCService(AppDbContext context, IValidator<SectionCDto> validator)
            : base(context, validator, SectionCode.C)
        {
        }

        protected override Task<SupplierRiskInformation?> GetEntityAsync(int supplierId, CancellationToken cancellationToken) =>
            _context.SupplierRiskInformation.FirstOrDefaultAsync(r => r.SupplierId == supplierId, cancellationToken);

        protected override SectionCDto CreateDefaultDto(Supplier supplier) =>
            new()
            {
                IsActualPlaceCompatible = true,
                CanBeVerified = true,
                ChangedAddressMoreThanTwice = false,
                ChangedKeyEmployeesMoreThanTwice = false,
                DisproportionateTransactions = false,
                UpdatedAt = null
            };

        protected override SectionCDto MapToDto(SupplierRiskInformation entity) =>
            new()
            {
                IsActualPlaceCompatible = entity.IsActualPlaceCompatible,
                ActualPlaceCompatibleDetails = entity.ActualPlaceCompatibleDetails,
                CanBeVerified = entity.CanBeVerified,
                CanBeVerifiedDetails = entity.CanBeVerifiedDetails,
                ChangedAddressMoreThanTwice = entity.ChangedAddressMoreThanTwice,
                ChangedAddressDetails = entity.ChangedAddressDetails,
                ChangedKeyEmployeesMoreThanTwice = entity.ChangedKeyEmployeesMoreThanTwice,
                ChangedKeyEmployeesDetails = entity.ChangedKeyEmployeesDetails,
                DisproportionateTransactions = entity.DisproportionateTransactions,
                DisproportionateTransactionsDetails = entity.DisproportionateTransactionsDetails,
                CommercialExplanation = entity.CommercialExplanation,
                UpdatedAt = entity.UpdatedAt
            };

        protected override SupplierRiskInformation CreateNewEntity(int supplierId, SectionCDto dto)
        {
            var entity = new SupplierRiskInformation { SupplierId = supplierId };
            MapToEntity(dto, entity);
            return entity;
        }

        protected override void MapToEntity(SectionCDto dto, SupplierRiskInformation entity)
        {
            entity.IsActualPlaceCompatible = dto.IsActualPlaceCompatible;
            entity.ActualPlaceCompatibleDetails = !dto.IsActualPlaceCompatible ? NullIfWhiteSpace(dto.ActualPlaceCompatibleDetails) : null;
            entity.CanBeVerified = dto.CanBeVerified;
            entity.CanBeVerifiedDetails = !dto.CanBeVerified ? NullIfWhiteSpace(dto.CanBeVerifiedDetails) : null;
            entity.ChangedAddressMoreThanTwice = dto.ChangedAddressMoreThanTwice;
            entity.ChangedAddressDetails = dto.ChangedAddressMoreThanTwice ? NullIfWhiteSpace(dto.ChangedAddressDetails) : null;
            entity.ChangedKeyEmployeesMoreThanTwice = dto.ChangedKeyEmployeesMoreThanTwice;
            entity.ChangedKeyEmployeesDetails = dto.ChangedKeyEmployeesMoreThanTwice ? NullIfWhiteSpace(dto.ChangedKeyEmployeesDetails) : null;
            entity.DisproportionateTransactions = dto.DisproportionateTransactions;
            entity.DisproportionateTransactionsDetails = dto.DisproportionateTransactions ? NullIfWhiteSpace(dto.DisproportionateTransactionsDetails) : null;

            bool hasTrigger = !dto.IsActualPlaceCompatible || !dto.CanBeVerified ||
                              dto.ChangedAddressMoreThanTwice || dto.ChangedKeyEmployeesMoreThanTwice ||
                              dto.DisproportionateTransactions;
            entity.CommercialExplanation = hasTrigger ? NullIfWhiteSpace(dto.CommercialExplanation) : NullIfWhiteSpace(dto.CommercialExplanation);
        }
    }

    // ── Section D: Business Profile ──────────────────────────────────────────
    public class SectionDService : BaseSectionService<SupplierBusinessProfile, SectionDDto>
    {
        public SectionDService(AppDbContext context, IValidator<SectionDDto> validator)
            : base(context, validator, SectionCode.D)
        {
        }

        protected override Task<SupplierBusinessProfile?> GetEntityAsync(int supplierId, CancellationToken cancellationToken) =>
            _context.SupplierBusinessProfiles.FirstOrDefaultAsync(d => d.SupplierId == supplierId, cancellationToken);

        protected override SectionDDto CreateDefaultDto(Supplier supplier) =>
            new()
            {
                CurrencyNormallyUsed = "AED",
                MainCountriesOfOperation = "United Arab Emirates",
                UpdatedAt = null
            };

        protected override SectionDDto MapToDto(SupplierBusinessProfile entity) =>
            new()
            {
                NatureOfBusiness = entity.NatureOfBusiness,
                MainProductsServices = entity.MainProductsServices,
                MainBusinessActivities = entity.MainBusinessActivities,
                ExpectedAnnualTransactionValue = entity.ExpectedAnnualTransactionValue,
                ExpectedTransactionFrequency = entity.ExpectedTransactionFrequency,
                CurrencyNormallyUsed = entity.CurrencyNormallyUsed,
                MainCountriesOfOperation = entity.MainCountriesOfOperation,
                ActsAsIntermediary = entity.ActsAsIntermediary,
                IntermediaryCommercialReason = entity.IntermediaryCommercialReason,
                UsesThirdPartyPaymentAccounts = entity.UsesThirdPartyPaymentAccounts,
                ThirdPartyPaymentExplanation = entity.ThirdPartyPaymentExplanation,
                UpdatedAt = entity.UpdatedAt
            };

        protected override SupplierBusinessProfile CreateNewEntity(int supplierId, SectionDDto dto)
        {
            var entity = new SupplierBusinessProfile { SupplierId = supplierId };
            MapToEntity(dto, entity);
            return entity;
        }

        protected override void MapToEntity(SectionDDto dto, SupplierBusinessProfile entity)
        {
            entity.NatureOfBusiness = dto.NatureOfBusiness.Trim();
            entity.MainProductsServices = dto.MainProductsServices.Trim();
            entity.MainBusinessActivities = dto.MainBusinessActivities.Trim();
            entity.ExpectedAnnualTransactionValue = dto.ExpectedAnnualTransactionValue;
            entity.ExpectedTransactionFrequency = dto.ExpectedTransactionFrequency.Trim();
            entity.CurrencyNormallyUsed = dto.CurrencyNormallyUsed.Trim().ToUpperInvariant();
            entity.MainCountriesOfOperation = dto.MainCountriesOfOperation.Trim();
            entity.ActsAsIntermediary = dto.ActsAsIntermediary;
            entity.IntermediaryCommercialReason = dto.ActsAsIntermediary ? NullIfWhiteSpace(dto.IntermediaryCommercialReason) : null;
            entity.UsesThirdPartyPaymentAccounts = dto.UsesThirdPartyPaymentAccounts;
            entity.ThirdPartyPaymentExplanation = dto.UsesThirdPartyPaymentAccounts ? NullIfWhiteSpace(dto.ThirdPartyPaymentExplanation) : null;
        }
    }

    // ── Section E: Bank Information ──────────────────────────────────────────
    public class SectionEService : BaseSectionService<SupplierBankInformation, SectionEDto>
    {
        public SectionEService(AppDbContext context, IValidator<SectionEDto> validator)
            : base(context, validator, SectionCode.E)
        {
        }

        protected override Task<SupplierBankInformation?> GetEntityAsync(int supplierId, CancellationToken cancellationToken) =>
            _context.SupplierBankInformation.FirstOrDefaultAsync(e => e.SupplierId == supplierId, cancellationToken);

        protected override SectionEDto CreateDefaultDto(Supplier supplier) =>
            new()
            {
                BankCountry = "AE",
                Currency = "AED",
                BelongsToSupplierForBusiness = true,
                UpdatedAt = null
            };

        protected override SectionEDto MapToDto(SupplierBankInformation entity) =>
            new()
            {
                BankName = entity.BankName,
                BankCountry = entity.BankCountry,
                AccountHolderName = entity.AccountHolderName,
                IBAN = entity.IBAN,
                AccountNumber = entity.AccountNumber,
                SwiftBic = entity.SwiftBic,
                Currency = entity.Currency,
                BelongsToSupplierForBusiness = entity.BelongsToSupplierForBusiness,
                UpdatedAt = entity.UpdatedAt
            };

        protected override SupplierBankInformation CreateNewEntity(int supplierId, SectionEDto dto)
        {
            var entity = new SupplierBankInformation { SupplierId = supplierId };
            MapToEntity(dto, entity);
            return entity;
        }

        protected override void MapToEntity(SectionEDto dto, SupplierBankInformation entity)
        {
            entity.BankName = dto.BankName.Trim();
            entity.BankCountry = dto.BankCountry.Trim().ToUpperInvariant();
            entity.AccountHolderName = dto.AccountHolderName.Trim();
            entity.IBAN = ValidationRules.NormalizeIban(dto.IBAN);
            entity.AccountNumber = NullIfWhiteSpace(dto.AccountNumber);
            entity.SwiftBic = ValidationRules.NormalizeSwift(dto.SwiftBic);
            entity.Currency = dto.Currency.Trim().ToUpperInvariant();
            entity.BelongsToSupplierForBusiness = dto.BelongsToSupplierForBusiness;
        }
    }

    // ── Section F: Enhanced Verification ─────────────────────────────────────
    public class SectionFService : BaseSectionService<SupplierEnhancedVerification, SectionFDto>
    {
        public SectionFService(AppDbContext context, IValidator<SectionFDto> validator)
            : base(context, validator, SectionCode.F)
        {
        }

        protected override Task<SupplierEnhancedVerification?> GetEntityAsync(int supplierId, CancellationToken cancellationToken) =>
            _context.SupplierEnhancedVerification.FirstOrDefaultAsync(f => f.SupplierId == supplierId, cancellationToken);

        protected override SectionFDto CreateDefaultDto(Supplier supplier) =>
            new()
            {
                Threshold375kMet = YesNoNaOption.NotApplicable.ToString(),
                UaeBankConfirmationAttached = YesNoNaOption.NotApplicable.ToString(),
                PublicWebsiteAvailable = YesNoNaOption.NotApplicable.ToString(),
                ClientReferencesAvailable = YesNoNaOption.NotApplicable.ToString(),
                PublicInfoReviewed = YesNoNaOption.ToBeAssessedByRecipient.ToString(),
                AdverseInfoIdentified = YesNoNaOption.No.ToString(),
                UpdatedAt = null
            };

        protected override SectionFDto MapToDto(SupplierEnhancedVerification entity) =>
            new()
            {
                Threshold375kMet = entity.Threshold375kMet.ToString(),
                UaeBankConfirmationAttached = entity.UaeBankConfirmationAttached.ToString(),
                PublicWebsiteAvailable = entity.PublicWebsiteAvailable.ToString(),
                ClientReferencesAvailable = entity.ClientReferencesAvailable.ToString(),
                PublicInfoReviewed = entity.PublicInfoReviewed.ToString(),
                AdverseInfoIdentified = entity.AdverseInfoIdentified.ToString(),
                UpdatedAt = entity.UpdatedAt
            };

        protected override SupplierEnhancedVerification CreateNewEntity(int supplierId, SectionFDto dto)
        {
            var entity = new SupplierEnhancedVerification { SupplierId = supplierId };
            MapToEntity(dto, entity);
            return entity;
        }

        private static YesNoNaOption ParseOption(string? val) =>
            Enum.TryParse<YesNoNaOption>(val, ignoreCase: true, out var res) ? res : YesNoNaOption.NotApplicable;

        protected override void MapToEntity(SectionFDto dto, SupplierEnhancedVerification entity)
        {
            entity.Threshold375kMet = ParseOption(dto.Threshold375kMet);
            entity.UaeBankConfirmationAttached = ParseOption(dto.UaeBankConfirmationAttached);
            entity.PublicWebsiteAvailable = ParseOption(dto.PublicWebsiteAvailable);
            entity.ClientReferencesAvailable = ParseOption(dto.ClientReferencesAvailable);
            entity.PublicInfoReviewed = ParseOption(dto.PublicInfoReviewed);
            entity.AdverseInfoIdentified = ParseOption(dto.AdverseInfoIdentified);
        }
    }

    // ── Section H: Declaration ───────────────────────────────────────────────
    public class SectionHService : BaseSectionService<SupplierDeclaration, SectionHDto>
    {
        public SectionHService(AppDbContext context, IValidator<SectionHDto> validator)
            : base(context, validator, SectionCode.H)
        {
        }

        protected override Task<SupplierDeclaration?> GetEntityAsync(int supplierId, CancellationToken cancellationToken) =>
            _context.SupplierDeclarations.FirstOrDefaultAsync(h => h.SupplierId == supplierId, cancellationToken);

        protected override SectionHDto CreateDefaultDto(Supplier supplier) =>
            new()
            {
                DeclarationDate = DateTime.UtcNow.Date,
                UpdatedAt = null
            };

        protected override SectionHDto MapToDto(SupplierDeclaration entity) =>
            new()
            {
                ConfirmTrueAccurate = entity.ConfirmTrueAccurate,
                UndertakeNotifyChanges = entity.UndertakeNotifyChanges,
                UnderstandComplianceUse = entity.UnderstandComplianceUse,
                AuthorisedSignatoryName = entity.AuthorisedSignatoryName,
                Designation = entity.Designation,
                DeclarationDate = entity.DeclarationDate == default ? DateTime.UtcNow.Date : entity.DeclarationDate,
                UpdatedAt = entity.UpdatedAt
            };

        protected override SupplierDeclaration CreateNewEntity(int supplierId, SectionHDto dto)
        {
            var entity = new SupplierDeclaration
            {
                SupplierId = supplierId,
                SignatureFilePath = string.Empty,
                CompanyStampFilePath = string.Empty
            };
            MapToEntity(dto, entity);
            return entity;
        }

        protected override void MapToEntity(SectionHDto dto, SupplierDeclaration entity)
        {
            entity.ConfirmTrueAccurate = dto.ConfirmTrueAccurate;
            entity.UndertakeNotifyChanges = dto.UndertakeNotifyChanges;
            entity.UnderstandComplianceUse = dto.UnderstandComplianceUse;
            entity.AuthorisedSignatoryName = dto.AuthorisedSignatoryName.Trim();
            entity.Designation = dto.Designation.Trim();
            entity.DeclarationDate = dto.DeclarationDate ?? DateTime.UtcNow.Date;
        }

        protected override SectionStatus DetermineSectionStatus(SupplierDeclaration entity)
        {
            bool textValid = entity.ConfirmTrueAccurate &&
                             entity.UndertakeNotifyChanges &&
                             entity.UnderstandComplianceUse &&
                             !string.IsNullOrWhiteSpace(entity.AuthorisedSignatoryName) &&
                             !string.IsNullOrWhiteSpace(entity.Designation);

            bool filesValid = !string.IsNullOrWhiteSpace(entity.SignatureFilePath) &&
                              (!DocumentService.RequireCompanyStamp || !string.IsNullOrWhiteSpace(entity.CompanyStampFilePath));

            return (textValid && filesValid) ? SectionStatus.Completed : SectionStatus.Saved;
        }
    }
}
