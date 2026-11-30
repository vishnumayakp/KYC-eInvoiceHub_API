using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections
{
    public abstract class BaseSectionDto
    {
        public DateTime? UpdatedAt { get; set; }
        public Dictionary<string, string[]> Warnings { get; set; } = new();
    }

    public class HeaderSectionDto : BaseSectionDto
    {
        public string SupplierName { get; set; } = string.Empty;
        public DateTime? DateSubmitted { get; set; }
        public string RecipientCustomer { get; set; } = "Safari Hypermarket LLC";
        public string? SupplierReferenceCode { get; set; }
    }

    public class SectionA1Dto : BaseSectionDto
    {
        public string LegalName { get; set; } = string.Empty;
        public bool TradingNameDiffers { get; set; }
        public string? TradingName { get; set; }
        public string LegalForm { get; set; } = string.Empty;
        public string CountryOfIncorporation { get; set; } = string.Empty;
        public string TradeLicenceNumber { get; set; } = string.Empty;
        public string LicenceIssuingAuthority { get; set; } = string.Empty;
        public DateTime LicenceIssueDate { get; set; }
        public DateTime LicenceExpiryDate { get; set; }
        public string? CertificateOfIncorporationNumber { get; set; }
        public string CorporateTaxNumber { get; set; } = string.Empty;
        public bool IsVatRegistered { get; set; }
        public string? VatRegistrationNumber { get; set; }
        public string Website { get; set; } = string.Empty;
        public string MainTelephoneNumber { get; set; } = string.Empty;
        public string GeneralEmailAddress { get; set; } = string.Empty;
    }

    public class SectionA2Dto : BaseSectionDto
    {
        public bool IsActualSameAsRegistered { get; set; }
        public string RegisteredAddress { get; set; } = string.Empty;
        public string ActualPlaceOfBusiness { get; set; } = string.Empty;
        public string AddressLine1 { get; set; } = string.Empty;
        public string? AddressLine2 { get; set; }
        public string City { get; set; } = string.Empty;
        public string EmirateStateProvince { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string? PostalCode { get; set; }
        public string? POBox { get; set; }
    }

    public class SectionA3Dto : BaseSectionDto
    {
        public string SupplierLegalNameForEInvoicing { get; set; } = string.Empty;
        public string? SellerTaxIdentifierTrn { get; set; }
        public string? SellerElectronicAddress { get; set; }
        public string? ElectronicAddressSchemeId { get; set; }
        public string LegalRegistrationIdentifier { get; set; } = string.Empty;
        public string LegalRegistrationIdentifierType { get; set; } = string.Empty;
        public string CountryCode { get; set; } = "AE";
        public string? EmirateSubdivisionCode { get; set; }
        public string PreferredEInvoicingContactEmail { get; set; } = string.Empty;
        public string? ErpAccountingSystemUsed { get; set; }
        public string? EInvoicingServiceProvider { get; set; }
        public bool IsPeppolIdAvailable { get; set; }
        public string? PeppolIdEndpointDetails { get; set; }
    }

    public class FullFormDataDto
    {
        public HeaderSectionDto Header { get; set; } = new();
        public SectionA1Dto SectionA1 { get; set; } = new();
        public SectionA2Dto SectionA2 { get; set; } = new();
        public SectionA3Dto SectionA3 { get; set; } = new();
        public SectionGResponseDto? SectionG { get; set; }
        public DeclarationMetadataDto? Declaration { get; set; }
    }

    public class DeclarationMetadataDto
    {
        public bool HasSignature { get; set; }
        public bool HasCompanyStamp { get; set; }
    }

    // ── Section B: Authorised Representatives ────────────────────────────────
    public class RepresentativeDto
    {
        public int? Id { get; set; }
        public string RoleType { get; set; } = string.Empty; // enum name
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public bool IsMandatory { get; set; }
    }

    public class SectionBDto : BaseSectionDto
    {
        public List<RepresentativeDto> Representatives { get; set; } = new();
    }

    // ── Section C: Risk Information ───────────────────────────────────────────
    public class SectionCDto : BaseSectionDto
    {
        /// <summary>Q1: Is actual place compatible? (false = risky trigger)</summary>
        public bool IsActualPlaceCompatible { get; set; }
        public string? ActualPlaceCompatibleDetails { get; set; }
        /// <summary>Q2: Can business activities be verified? (false = risky trigger)</summary>
        public bool CanBeVerified { get; set; }
        public string? CanBeVerifiedDetails { get; set; }
        /// <summary>Q3: Changed address more than twice in 2 years? (true = risky trigger)</summary>
        public bool ChangedAddressMoreThanTwice { get; set; }
        public string? ChangedAddressDetails { get; set; }
        /// <summary>Q4: Changed key employees more than twice in 2 years? (true = risky trigger)</summary>
        public bool ChangedKeyEmployeesMoreThanTwice { get; set; }
        public string? ChangedKeyEmployeesDetails { get; set; }
        /// <summary>Q5: Disproportionate transactions? (true = risky trigger)</summary>
        public bool DisproportionateTransactions { get; set; }
        public string? DisproportionateTransactionsDetails { get; set; }
        /// <summary>Required when any risk trigger fires.</summary>
        public string? CommercialExplanation { get; set; }
    }

    // ── Section D: Business Profile ───────────────────────────────────────────
    public class SectionDDto : BaseSectionDto
    {
        public string NatureOfBusiness { get; set; } = string.Empty;
        public string MainProductsServices { get; set; } = string.Empty;
        public string MainBusinessActivities { get; set; } = string.Empty;
        public decimal ExpectedAnnualTransactionValue { get; set; }
        public string ExpectedTransactionFrequency { get; set; } = string.Empty;
        public string CurrencyNormallyUsed { get; set; } = string.Empty;
        public string MainCountriesOfOperation { get; set; } = string.Empty;
        public bool ActsAsIntermediary { get; set; }
        public string? IntermediaryCommercialReason { get; set; }
        public bool UsesThirdPartyPaymentAccounts { get; set; }
        public string? ThirdPartyPaymentExplanation { get; set; }
    }

    // ── Section E: Bank Information ───────────────────────────────────────────
    public class SectionEDto : BaseSectionDto
    {
        public string BankName { get; set; } = string.Empty;
        public string BankCountry { get; set; } = string.Empty;
        public string AccountHolderName { get; set; } = string.Empty;
        public string IBAN { get; set; } = string.Empty;
        public string? AccountNumber { get; set; }
        public string SwiftBic { get; set; } = string.Empty;
        public string Currency { get; set; } = string.Empty;
        public bool BelongsToSupplierForBusiness { get; set; }
    }

    // ── Section F: Enhanced Verification ─────────────────────────────────────
    public class SectionFDto : BaseSectionDto
    {
        public string Threshold375kMet { get; set; } = "NotApplicable";
        public string UaeBankConfirmationAttached { get; set; } = "NotApplicable";
        public string PublicWebsiteAvailable { get; set; } = "NotApplicable";
        public string ClientReferencesAvailable { get; set; } = "NotApplicable";
        public string PublicInfoReviewed { get; set; } = "NotApplicable";
        public string AdverseInfoIdentified { get; set; } = "NotApplicable";
    }

    // ── Section H: Declaration ────────────────────────────────────────────────
    public class SectionHDto : BaseSectionDto
    {
        public bool ConfirmTrueAccurate { get; set; }
        public bool UndertakeNotifyChanges { get; set; }
        public bool UnderstandComplianceUse { get; set; }
        public string AuthorisedSignatoryName { get; set; } = string.Empty;
        public string Designation { get; set; } = string.Empty;
        public DateTime? DeclarationDate { get; set; }
        // Signature and stamp are uploaded separately via Phase 8 endpoints
    }
}
