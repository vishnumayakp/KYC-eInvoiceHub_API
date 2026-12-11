namespace KYC_eInvoiceHub.Business.Validation
{
    public enum FieldRequirementKind
    {
        Mandatory,
        Conditional
    }

    /// <summary>
    /// Single source-of-truth requirement metadata for KYC form fields, aligned with
    /// SectionA1Validator..SectionHValidator. Used by the Excel exporter so [MANDATORY]
    /// and [CONDITIONAL] prefixes are never retyped or drifted from validation rules.
    /// </summary>
    public static class SectionFieldMetadata
    {
        private static readonly IReadOnlyDictionary<string, FieldRequirementKind> Requirements =
            new Dictionary<string, FieldRequirementKind>(StringComparer.OrdinalIgnoreCase)
            {
                // A1 — Supplier Legal Information (SectionA1Validator)
                ["A1.LegalName"] = FieldRequirementKind.Mandatory,
                ["A1.TradingName"] = FieldRequirementKind.Conditional,
                ["A1.LegalForm"] = FieldRequirementKind.Mandatory,
                ["A1.CountryOfIncorporation"] = FieldRequirementKind.Mandatory,
                ["A1.TradeLicenceNumber"] = FieldRequirementKind.Mandatory,
                ["A1.LicenceIssuingAuthority"] = FieldRequirementKind.Mandatory,
                ["A1.LicenceIssueDate"] = FieldRequirementKind.Mandatory,
                ["A1.LicenceExpiryDate"] = FieldRequirementKind.Mandatory,
                ["A1.CertificateOfIncorporationNumber"] = FieldRequirementKind.Conditional,
                ["A1.CorporateTaxNumber"] = FieldRequirementKind.Mandatory,
                ["A1.VatRegistrationNumber"] = FieldRequirementKind.Conditional,
                ["A1.Website"] = FieldRequirementKind.Mandatory,
                ["A1.MainTelephoneNumber"] = FieldRequirementKind.Mandatory,
                ["A1.GeneralEmailAddress"] = FieldRequirementKind.Mandatory,

                // A2 — Registered and Business Address (SectionA2Validator)
                ["A2.RegisteredAddress"] = FieldRequirementKind.Mandatory,
                ["A2.ActualPlaceOfBusiness"] = FieldRequirementKind.Mandatory,
                ["A2.AddressLine1"] = FieldRequirementKind.Mandatory,
                ["A2.AddressLine2"] = FieldRequirementKind.Conditional,
                ["A2.City"] = FieldRequirementKind.Mandatory,
                ["A2.EmirateStateProvince"] = FieldRequirementKind.Mandatory,
                ["A2.Country"] = FieldRequirementKind.Mandatory,
                ["A2.PostalCode"] = FieldRequirementKind.Conditional,
                ["A2.PoBox"] = FieldRequirementKind.Conditional,
                ["A2.IsActualSameAsRegistered"] = FieldRequirementKind.Mandatory,

                // A3 — UAE e-Invoicing Information (SectionA3Validator)
                ["A3.SupplierLegalNameForEInvoicing"] = FieldRequirementKind.Mandatory,
                ["A3.SellerTaxIdentifierTrn"] = FieldRequirementKind.Conditional,
                ["A3.SellerElectronicAddress"] = FieldRequirementKind.Conditional,
                ["A3.ElectronicAddressSchemeId"] = FieldRequirementKind.Conditional,
                ["A3.LegalRegistrationIdentifier"] = FieldRequirementKind.Mandatory,
                ["A3.LegalRegistrationIdentifierType"] = FieldRequirementKind.Mandatory,
                ["A3.CountryCode"] = FieldRequirementKind.Mandatory,
                ["A3.EmirateSubdivisionCode"] = FieldRequirementKind.Conditional,
                ["A3.PreferredEInvoicingContactEmail"] = FieldRequirementKind.Mandatory,
                ["A3.ErpAccountingSystemUsed"] = FieldRequirementKind.Conditional,
                ["A3.EInvoicingServiceProvider"] = FieldRequirementKind.Conditional,
                ["A3.PeppolIdEndpointDetails"] = FieldRequirementKind.Conditional,

                // D — Business & Transaction Profile (SectionDValidator)
                ["D.NatureOfBusiness"] = FieldRequirementKind.Mandatory,
                ["D.MainProductsServices"] = FieldRequirementKind.Mandatory,
                ["D.MainBusinessActivities"] = FieldRequirementKind.Mandatory,
                ["D.ExpectedAnnualTransactionValue"] = FieldRequirementKind.Mandatory,
                ["D.ExpectedTransactionFrequency"] = FieldRequirementKind.Mandatory,
                ["D.CurrencyNormallyUsed"] = FieldRequirementKind.Mandatory,
                ["D.MainCountriesOfOperation"] = FieldRequirementKind.Mandatory,
                ["D.ActsAsIntermediary"] = FieldRequirementKind.Mandatory,
                ["D.IntermediaryCommercialReason"] = FieldRequirementKind.Conditional,
                ["D.UsesThirdPartyPaymentAccounts"] = FieldRequirementKind.Mandatory,
                ["D.ThirdPartyPaymentExplanation"] = FieldRequirementKind.Conditional,

                // E — Bank Information (SectionEValidator)
                ["E.BankName"] = FieldRequirementKind.Mandatory,
                ["E.BankCountry"] = FieldRequirementKind.Mandatory,
                ["E.AccountHolderName"] = FieldRequirementKind.Mandatory,
                ["E.Iban"] = FieldRequirementKind.Mandatory,
                ["E.AccountNumber"] = FieldRequirementKind.Conditional,
                ["E.SwiftBic"] = FieldRequirementKind.Mandatory,
                ["E.Currency"] = FieldRequirementKind.Mandatory,
                ["E.BelongsToSupplierForBusiness"] = FieldRequirementKind.Mandatory,

                // H — Declaration & Consent (SectionHValidator)
                ["H.AuthorisedSignatoryName"] = FieldRequirementKind.Mandatory,
                ["H.Designation"] = FieldRequirementKind.Mandatory,
                ["H.Signature"] = FieldRequirementKind.Mandatory,
                ["H.DeclarationDate"] = FieldRequirementKind.Mandatory,
                ["H.CompanyStamp"] = FieldRequirementKind.Mandatory,
            };

        public static FieldRequirementKind GetRequirement(string fieldKey)
        {
            if (Requirements.TryGetValue(fieldKey, out var kind))
                return kind;
            throw new KeyNotFoundException($"No validation metadata registered for field key '{fieldKey}'.");
        }

        public static string GetPrefix(string fieldKey) =>
            GetRequirement(fieldKey) == FieldRequirementKind.Mandatory ? "[MANDATORY]" : "[CONDITIONAL]";

        public static string FormatLabel(string fieldKey, string label) =>
            $"{GetPrefix(fieldKey)} {label}";

        public static IReadOnlyDictionary<string, FieldRequirementKind> All => Requirements;
    }
}
