using FluentValidation;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;
using KYC_eInvoiceHub.Business.Validation;

namespace KYC_eInvoiceHub.Business.Validators.Sections
{
    internal static class FluentRuleExtensions
    {
        public static IRuleBuilderOptionsConditions<T, TProperty> UseRule<T, TProperty>(
            this IRuleBuilder<T, TProperty> rule,
            Func<TProperty, string?> validate)
        {
            return rule.Custom((val, ctx) =>
            {
                var msg = validate(val);
                if (msg != null) ctx.AddFailure(msg);
            });
        }
    }

    // ── HEADER ────────────────────────────────────────────────────────────────
    public class HeaderSectionValidator : AbstractValidator<HeaderSectionDto>
    {
        public HeaderSectionValidator()
        {
            RuleFor(x => x.SupplierName)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Supplier name", 200, required: true));

            RuleFor(x => x.SupplierReferenceCode)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Supplier reference / vendor code", 100, required: false));
        }
    }

    // ── A1: Legal Information ─────────────────────────────────────────────────
    public class SectionA1Validator : AbstractValidator<SectionA1Dto>
    {
        public SectionA1Validator()
        {
            RuleFor(x => x.LegalName)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Legal Name", 250, required: true));

            When(x => x.TradingNameDiffers, () =>
            {
                RuleFor(x => x.TradingName)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Trading Name is required when it differs from Legal Name."
                        : ValidationRules.ValidateFreeText(v, "Trading Name", 250, required: true));
            });

            When(x => !x.TradingNameDiffers, () =>
            {
                RuleFor(x => x.TradingName)
                    .UseRule(v => ValidationRules.ValidateFreeText(v, "Trading Name", 250, required: false));
            });

            RuleFor(x => x.LegalForm)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Legal Form", 100, required: true));

            RuleFor(x => x.CountryOfIncorporation)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Country of Incorporation", 100, required: true));

            RuleFor(x => x.TradeLicenceNumber)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Trade / Commercial Licence Number", 100, required: true));

            RuleFor(x => x.LicenceIssuingAuthority)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Licence Issuing Authority", 200, required: true));

            RuleFor(x => x.LicenceIssueDate)
                .UseRule(d => ValidationRules.ValidateLicenceIssueDate(d));

            RuleFor(x => x.LicenceExpiryDate)
                .Custom((expiry, ctx) =>
                {
                    var issue = ctx.InstanceToValidate.LicenceIssueDate;
                    var msg = ValidationRules.ValidateLicenceExpiryDate(issue, expiry);
                    if (msg != null) ctx.AddFailure("LicenceExpiryDate", msg);
                });

            RuleFor(x => x.CertificateOfIncorporationNumber)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Certificate of Incorporation Number", 100, required: false));

            RuleFor(x => x.CorporateTaxNumber)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Corporate Tax Registration / Tax Identification Number", 100, required: true));

            When(x => x.IsVatRegistered, () =>
            {
                RuleFor(x => x.VatRegistrationNumber)
                    .UseRule(v => ValidationRules.ValidateTrnRequired(v));
            });

            When(x => !x.IsVatRegistered && !string.IsNullOrWhiteSpace(x.VatRegistrationNumber), () =>
            {
                RuleFor(x => x.VatRegistrationNumber)
                    .UseRule(v => ValidationRules.ValidateTrn(v));
            });

            RuleFor(x => x.Website)
                .UseRule(v => ValidationRules.ValidateWebsite(v));

            RuleFor(x => x.MainTelephoneNumber)
                .UseRule(v => ValidationRules.ValidatePhone(v));

            RuleFor(x => x.GeneralEmailAddress)
                .UseRule(v => ValidationRules.ValidateEmail(v));
        }
    }

    // ── A2: Address ───────────────────────────────────────────────────────────
    public class SectionA2Validator : AbstractValidator<SectionA2Dto>
    {
        public SectionA2Validator()
        {
            RuleFor(x => x.RegisteredAddress)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Registered Address", 500, required: true));

            When(x => !x.IsActualSameAsRegistered, () =>
            {
                RuleFor(x => x.ActualPlaceOfBusiness)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Actual Place of Business is required when different from Registered Address."
                        : ValidationRules.ValidateFreeText(v, "Actual Place of Business", 500, required: true));
            });

            RuleFor(x => x.AddressLine1)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Address Line 1", 250, required: true));

            RuleFor(x => x.AddressLine2)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Address Line 2", 250, required: false));

            RuleFor(x => x.City)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "City", 100, required: true));

            RuleFor(x => x.EmirateStateProvince)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Emirate / State / Province", 100, required: true));

            RuleFor(x => x.Country)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Country", 100, required: true));

            RuleFor(x => x.PostalCode)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Postal Code", 20, required: false));

            RuleFor(x => x.POBox)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "PO Box", 20, required: false));
        }
    }

    // ── A3: e-Invoicing ───────────────────────────────────────────────────────
    public class SectionA3Validator : AbstractValidator<SectionA3Dto>
    {
        public SectionA3Validator()
        {
            RuleFor(x => x.SupplierLegalNameForEInvoicing)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Supplier Legal Name for e-Invoicing", 250, required: true));

            RuleFor(x => x.SellerTaxIdentifierTrn)
                .UseRule(v => string.IsNullOrWhiteSpace(v) ? null : ValidationRules.ValidateTrn(v));

            RuleFor(x => x.SellerElectronicAddress)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Seller Electronic Address", 200, required: false));

            When(x => !string.IsNullOrWhiteSpace(x.SellerElectronicAddress), () =>
            {
                RuleFor(x => x.ElectronicAddressSchemeId)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Electronic Address Scheme Identifier is required when Seller Electronic Address is provided."
                        : ValidationRules.ValidateFreeText(v, "Electronic Address Scheme Identifier", 50, required: true));
            });

            RuleFor(x => x.LegalRegistrationIdentifier)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Legal Registration Identifier", 100, required: true));

            RuleFor(x => x.LegalRegistrationIdentifierType)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Legal Registration Identifier Type", 100, required: true));

            RuleFor(x => x.CountryCode)
                .UseRule(v => ValidationRules.ValidateCountryCode(v));

            When(x => string.Equals(x.CountryCode?.Trim(), "AE", StringComparison.OrdinalIgnoreCase), () =>
            {
                RuleFor(x => x.EmirateSubdivisionCode)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Emirate / Country Subdivision Code is required when Country Code is AE."
                        : ValidationRules.ValidateFreeText(v, "Emirate Subdivision Code", 20, required: true));
            });

            RuleFor(x => x.PreferredEInvoicingContactEmail)
                .UseRule(v => ValidationRules.ValidateEmail(v));

            RuleFor(x => x.ErpAccountingSystemUsed)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "ERP / Accounting System Used", 150, required: false));

            RuleFor(x => x.EInvoicingServiceProvider)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "e-Invoicing Service Provider", 200, required: false));

            When(x => x.IsPeppolIdAvailable, () =>
            {
                RuleFor(x => x.PeppolIdEndpointDetails)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Peppol ID / Endpoint Details are required when Peppol ID is available."
                        : ValidationRules.ValidateFreeText(v, "Peppol ID Details", 250, required: true));
            });
        }
    }

    // ── B: Representatives ────────────────────────────────────────────────────
    public class SectionBValidator : AbstractValidator<SectionBDto>
    {
        public SectionBValidator()
        {
            RuleForEach(x => x.Representatives).SetValidator(new RepresentativeDtoValidator());
        }
    }

    public class RepresentativeDtoValidator : AbstractValidator<RepresentativeDto>
    {
        private static readonly HashSet<string> MandatoryRoles = new(StringComparer.OrdinalIgnoreCase)
        {
            "CompanyHeadCeo", "SalesManager", "SalesSupervisor", "SalesMan"
        };

        private static bool IsRoleMandatory(RepresentativeDto dto) =>
            dto.IsMandatory || MandatoryRoles.Contains(dto.RoleType ?? string.Empty);

        public RepresentativeDtoValidator()
        {
            When(IsRoleMandatory, () =>
            {
                RuleFor(x => x.Name)
                    .UseRule(v => ValidationRules.ValidateFreeText(v, "Representative name", 200, required: true));

                RuleFor(x => x.Email)
                    .UseRule(v => ValidationRules.ValidateEmail(v));

                RuleFor(x => x.Phone)
                    .UseRule(v => ValidationRules.ValidatePhone(v));
            });

            When(x => !IsRoleMandatory(x), () =>
            {
                RuleFor(x => x.Name)
                    .UseRule(v => ValidationRules.ValidateFreeText(v, "Representative name", 200, required: false));

                When(x => !string.IsNullOrWhiteSpace(x.Email), () =>
                {
                    RuleFor(x => x.Email)
                        .UseRule(v => ValidationRules.ValidateEmail(v));
                });

                When(x => !string.IsNullOrWhiteSpace(x.Phone), () =>
                {
                    RuleFor(x => x.Phone)
                        .UseRule(v => ValidationRules.ValidatePhone(v));
                });
            });
        }
    }

    // ── C: Risk ───────────────────────────────────────────────────────────────
    public class SectionCValidator : AbstractValidator<SectionCDto>
    {
        private static bool HasRiskTrigger(SectionCDto x) =>
            !x.IsActualPlaceCompatible ||
            !x.CanBeVerified ||
            x.ChangedAddressMoreThanTwice ||
            x.ChangedKeyEmployeesMoreThanTwice ||
            x.DisproportionateTransactions;

        public SectionCValidator()
        {
            When(x => !x.IsActualPlaceCompatible, () =>
            {
                RuleFor(x => x.ActualPlaceCompatibleDetails)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Details are required when the actual place is not compatible."
                        : ValidationRules.ValidateFreeText(v, "Details", 500, required: true));
            });

            When(x => !x.CanBeVerified, () =>
            {
                RuleFor(x => x.CanBeVerifiedDetails)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Details are required when business activities cannot be verified."
                        : ValidationRules.ValidateFreeText(v, "Details", 500, required: true));
            });

            When(x => x.ChangedAddressMoreThanTwice, () =>
            {
                RuleFor(x => x.ChangedAddressDetails)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Details are required when address changed more than twice."
                        : ValidationRules.ValidateFreeText(v, "Details", 500, required: true));
            });

            When(x => x.ChangedKeyEmployeesMoreThanTwice, () =>
            {
                RuleFor(x => x.ChangedKeyEmployeesDetails)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Details are required when key employees changed more than twice."
                        : ValidationRules.ValidateFreeText(v, "Details", 500, required: true));
            });

            When(x => x.DisproportionateTransactions, () =>
            {
                RuleFor(x => x.DisproportionateTransactionsDetails)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Details are required when disproportionate transactions are present."
                        : ValidationRules.ValidateFreeText(v, "Details", 500, required: true));
            });

            When(HasRiskTrigger, () =>
            {
                RuleFor(x => x.CommercialExplanation)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Commercial Explanation is required when any risk trigger is present."
                        : ValidationRules.ValidateFreeText(v, "Commercial Explanation", 1000, required: true));
            });
        }
    }

    // ── D: Business Profile ───────────────────────────────────────────────────
    public class SectionDValidator : AbstractValidator<SectionDDto>
    {
        public SectionDValidator()
        {
            RuleFor(x => x.NatureOfBusiness)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Nature of Business", 500, required: true));

            RuleFor(x => x.MainProductsServices)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Main Products / Services", 500, required: true));

            RuleFor(x => x.MainBusinessActivities)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Main Business Activities", 500, required: true));

            RuleFor(x => x.ExpectedAnnualTransactionValue)
                .UseRule(v => ValidationRules.ValidateTransactionValue(v));

            RuleFor(x => x.ExpectedTransactionFrequency)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Expected Transaction Frequency", 100, required: true));

            RuleFor(x => x.CurrencyNormallyUsed)
                .UseRule(v => ValidationRules.ValidateCurrency(v));

            RuleFor(x => x.MainCountriesOfOperation)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Main Countries of Operation", 300, required: true));

            When(x => x.ActsAsIntermediary, () =>
            {
                RuleFor(x => x.IntermediaryCommercialReason)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Intermediary Commercial Reason is required when acting as intermediary."
                        : ValidationRules.ValidateFreeText(v, "Intermediary Commercial Reason", 1000, required: true));
            });

            When(x => x.UsesThirdPartyPaymentAccounts, () =>
            {
                RuleFor(x => x.ThirdPartyPaymentExplanation)
                    .UseRule(v => string.IsNullOrWhiteSpace(v)
                        ? "Third-Party Payment Explanation is required when using third-party payment accounts."
                        : ValidationRules.ValidateFreeText(v, "Third-Party Payment Explanation", 1000, required: true));
            });
        }
    }

    // ── E: Bank ───────────────────────────────────────────────────────────────
    public class SectionEValidator : AbstractValidator<SectionEDto>
    {
        public SectionEValidator()
        {
            RuleFor(x => x.BankName)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Bank Name", 200, required: true));

            RuleFor(x => x.BankCountry)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Bank Country", 100, required: true));

            RuleFor(x => x.AccountHolderName)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Account Holder Name", 250, required: true));

            RuleFor(x => x.IBAN)
                .Custom((iban, ctx) =>
                {
                    var dto = ctx.InstanceToValidate;
                    var msg = ValidationRules.ValidateIban(iban, dto.BankCountry, dto.AccountNumber);
                    if (msg != null) ctx.AddFailure("IBAN", msg);
                });

            RuleFor(x => x.AccountNumber)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Account Number", 50, required: false));

            RuleFor(x => x.SwiftBic)
                .UseRule(v => ValidationRules.ValidateSwift(v));

            RuleFor(x => x.Currency)
                .UseRule(v => ValidationRules.ValidateCurrency(v));
        }
    }

    // ── F: Enhanced Verification ──────────────────────────────────────────────
    public class SectionFValidator : AbstractValidator<SectionFDto>
    {
        private static readonly HashSet<string> ValidOptions =
            new(StringComparer.OrdinalIgnoreCase) { "Yes", "No", "NotApplicable", "ToBeAssessedByRecipient" };

        public SectionFValidator()
        {
            RuleFor(x => x.Threshold375kMet)
                .Must(v => ValidOptions.Contains(v ?? ""))
                .WithMessage("Threshold 375k Met must be one of: Yes, No, NotApplicable, ToBeAssessedByRecipient.");

            RuleFor(x => x.UaeBankConfirmationAttached)
                .Must(v => ValidOptions.Contains(v ?? ""))
                .WithMessage("UAE Bank Confirmation Attached must be one of: Yes, No, NotApplicable, ToBeAssessedByRecipient.");

            RuleFor(x => x.PublicWebsiteAvailable)
                .Must(v => ValidOptions.Contains(v ?? ""))
                .WithMessage("Public Website Available must be one of: Yes, No, NotApplicable, ToBeAssessedByRecipient.");

            RuleFor(x => x.ClientReferencesAvailable)
                .Must(v => ValidOptions.Contains(v ?? ""))
                .WithMessage("Client References Available must be one of: Yes, No, NotApplicable, ToBeAssessedByRecipient.");

            RuleFor(x => x.PublicInfoReviewed)
                .Must(v => ValidOptions.Contains(v ?? ""))
                .WithMessage("Public Info Reviewed must be one of: Yes, No, NotApplicable, ToBeAssessedByRecipient.");

            RuleFor(x => x.AdverseInfoIdentified)
                .Must(v => ValidOptions.Contains(v ?? ""))
                .WithMessage("Adverse Info Identified must be one of: Yes, No, NotApplicable, ToBeAssessedByRecipient.");
        }
    }

    // ── H: Declaration ────────────────────────────────────────────────────────
    public class SectionHValidator : AbstractValidator<SectionHDto>
    {
        public SectionHValidator()
        {
            RuleFor(x => x.ConfirmTrueAccurate)
                .Equal(true).WithMessage("You must confirm that the information is true and accurate.");

            RuleFor(x => x.UndertakeNotifyChanges)
                .Equal(true).WithMessage("You must undertake to notify changes.");

            RuleFor(x => x.UnderstandComplianceUse)
                .Equal(true).WithMessage("You must confirm that you understand the compliance use.");

            RuleFor(x => x.AuthorisedSignatoryName)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Authorised Signatory Name", 200, required: true));

            RuleFor(x => x.Designation)
                .UseRule(v => ValidationRules.ValidateFreeText(v, "Designation", 150, required: true));

            RuleFor(x => x.DeclarationDate)
                .UseRule(d => ValidationRules.ValidateDeclarationDate(d));
        }
    }
}
