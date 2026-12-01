using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.Business.Services.Admin
{
    /// <summary>
    /// Pure, stateless risk flag evaluator for Admin review.
    /// Risk flags are strictly admin-only and never returned to suppliers.
    /// </summary>
    public static class RiskFlagService
    {
        public const int LicenceExpiringSoonDays = 60;
        public const decimal EnhancedVerificationThresholdAed = 375_000m;
        public const int MaxNormalResubmissions = 2;

        public static List<RiskFlagDto> Evaluate(
            SupplierLegalInformation? a1,
            SupplierEInvoiceInformation? a3,
            SupplierRiskInformation? c,
            SupplierBusinessProfile? d,
            SupplierBankInformation? e,
            SupplierEnhancedVerification? f,
            IReadOnlyCollection<SupplierDocument> documents,
            IReadOnlyDictionary<string, bool> documentRequirements,
            int resubmissionCount,
            DateTime? utcNow = null)
        {
            var flags = new List<RiskFlagDto>();
            var today = (utcNow ?? DateTime.UtcNow).Date;

            // 1. Section C: Risk indicators (Q3-Q5 Yes = High; Q1-Q2 No = Medium)
            if (c != null)
            {
                if (c.ChangedAddressMoreThanTwice ||
                    c.ChangedKeyEmployeesMoreThanTwice ||
                    c.DisproportionateTransactions)
                {
                    flags.Add(new RiskFlagDto
                    {
                        Code = "RISK_INDICATOR_TRIGGERED",
                        Severity = "High",
                        Message = "One or more Section C risk indicators were answered Yes.",
                        RelatedSection = SectionCode.C
                    });
                }

                if (!c.IsActualPlaceCompatible || !c.CanBeVerified)
                {
                    flags.Add(new RiskFlagDto
                    {
                        Code = "PREMISES_VERIFICATION_CONCERN",
                        Severity = "Medium",
                        Message = "Section C premises compatibility or verification question was answered No.",
                        RelatedSection = SectionCode.C
                    });
                }
            }

            // 2. A1 TRN differs from A3 Seller Tax Identifier (High)
            if (a1 != null && a3 != null)
            {
                var trn1 = a1.VatRegistrationNumber?.Trim();
                var trn3 = a3.SellerTaxIdentifierTrn?.Trim();
                if (!string.IsNullOrWhiteSpace(trn1) &&
                    !string.IsNullOrWhiteSpace(trn3) &&
                    !string.Equals(trn1, trn3, StringComparison.OrdinalIgnoreCase))
                {
                    flags.Add(new RiskFlagDto
                    {
                        Code = "TRN_MISMATCH",
                        Severity = "High",
                        Message = "Section A1 VAT/TRN differs from Section A3 Seller Tax Identifier.",
                        RelatedSection = SectionCode.A3
                    });
                }
            }

            // 3. Trade Licence expired (High) or expiring within 60 days (Medium)
            if (a1 != null && a1.LicenceExpiryDate != default)
            {
                var expiry = a1.LicenceExpiryDate.Date;
                if (expiry < today)
                {
                    flags.Add(new RiskFlagDto
                    {
                        Code = "LICENCE_EXPIRED",
                        Severity = "High",
                        Message = "Trade licence has already expired.",
                        RelatedSection = SectionCode.A1
                    });
                }
                else if (expiry <= today.AddDays(LicenceExpiringSoonDays))
                {
                    flags.Add(new RiskFlagDto
                    {
                        Code = "LICENCE_EXPIRING_SOON",
                        Severity = "Medium",
                        Message = $"Trade licence expires within {LicenceExpiringSoonDays} days.",
                        RelatedSection = SectionCode.A1
                    });
                }
            }

            // 4. Section D: Third-party payment (Medium) & Intermediary (Low)
            if (d != null)
            {
                if (d.UsesThirdPartyPaymentAccounts)
                {
                    flags.Add(new RiskFlagDto
                    {
                        Code = "THIRD_PARTY_PAYMENT",
                        Severity = "Medium",
                        Message = "Supplier uses third-party payment accounts.",
                        RelatedSection = SectionCode.D
                    });
                }

                if (d.ActsAsIntermediary)
                {
                    flags.Add(new RiskFlagDto
                    {
                        Code = "ACTS_AS_INTERMEDIARY",
                        Severity = "Low",
                        Message = "Supplier acts as an intermediary.",
                        RelatedSection = SectionCode.D
                    });
                }

                // 5. Expected annual transaction value >= AED 375,000 (Low)
                //    + Section F bank confirmation No or missing while threshold met (Medium)
                if (d.ExpectedAnnualTransactionValue >= EnhancedVerificationThresholdAed)
                {
                    flags.Add(new RiskFlagDto
                    {
                        Code = "ENHANCED_THRESHOLD_MET",
                        Severity = "Low",
                        Message = "Enhanced verification threshold (AED 375,000) met or exceeded.",
                        RelatedSection = SectionCode.D
                    });

                    if (f == null || f.UaeBankConfirmationAttached == YesNoNaOption.No)
                    {
                        flags.Add(new RiskFlagDto
                        {
                            Code = "BANK_CONFIRMATION_MISSING_ABOVE_THRESHOLD",
                            Severity = "Medium",
                            Message = "Enhanced verification threshold is met but UAE bank confirmation is No or missing.",
                            RelatedSection = SectionCode.F
                        });
                    }
                }
            }

            // 6. Section F: Any adverse information identified = Yes (High)
            if (f != null && f.AdverseInfoIdentified == YesNoNaOption.Yes)
            {
                flags.Add(new RiskFlagDto
                {
                    Code = "ADVERSE_INFO_IDENTIFIED",
                    Severity = "High",
                    Message = "Adverse information was identified in Section F.",
                    RelatedSection = SectionCode.F
                });
            }

            // 7. Bank Country differs from Country of Incorporation (Low)
            if (a1 != null && e != null &&
                !string.IsNullOrWhiteSpace(a1.CountryOfIncorporation) &&
                !string.IsNullOrWhiteSpace(e.BankCountry))
            {
                var incCountry = NormalizeCountryForComparison(a1.CountryOfIncorporation);
                var bankCountry = NormalizeCountryForComparison(e.BankCountry);
                if (!string.Equals(incCountry, bankCountry, StringComparison.OrdinalIgnoreCase))
                {
                    flags.Add(new RiskFlagDto
                    {
                        Code = "CROSS_BORDER_BANK",
                        Severity = "Low",
                        Message = "Bank country differs from country of incorporation.",
                        RelatedSection = SectionCode.E
                    });
                }
            }

            // 8. Missing required documents or rejected documents (Medium)
            var uploadedByCode = documents
                .GroupBy(doc => doc.DocumentTypeCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UploadedAt).First(), StringComparer.OrdinalIgnoreCase);

            bool hasMissingRequired = documentRequirements.Any(kvp => kvp.Value && !uploadedByCode.ContainsKey(kvp.Key));
            bool hasRejectedDoc = uploadedByCode.Values.Any(doc => doc.UploadStatus == UploadStatus.Rejected);

            if (hasMissingRequired || hasRejectedDoc)
            {
                flags.Add(new RiskFlagDto
                {
                    Code = "DOCUMENT_ISSUES",
                    Severity = "Medium",
                    Message = hasRejectedDoc && hasMissingRequired
                        ? "One or more required documents are missing and some uploaded documents were rejected."
                        : hasRejectedDoc
                            ? "One or more uploaded documents have been marked Rejected."
                            : "One or more required documents are missing.",
                    RelatedSection = SectionCode.G
                });
            }

            // 9. Resubmitted more than twice (Low)
            if (resubmissionCount > MaxNormalResubmissions)
            {
                flags.Add(new RiskFlagDto
                {
                    Code = "MULTIPLE_RESUBMISSIONS",
                    Severity = "Low",
                    Message = $"Supplier has resubmitted more than {MaxNormalResubmissions} times.",
                    RelatedSection = SectionCode.HEADER
                });
            }

            return flags;
        }

        public static int CountHighAndMedium(IEnumerable<RiskFlagDto> flags) =>
            flags.Count(f =>
                string.Equals(f.Severity, "High", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f.Severity, "Medium", StringComparison.OrdinalIgnoreCase));

        private static string NormalizeCountryForComparison(string country)
        {
            var trimmed = country.Trim().ToUpperInvariant();
            if (trimmed is "AE" or "UAE" or "UNITED ARAB EMIRATES") return "AE";
            if (trimmed is "GB" or "UK" or "UNITED KINGDOM") return "GB";
            if (trimmed is "US" or "USA" or "UNITED STATES" or "UNITED STATES OF AMERICA") return "US";
            return trimmed;
        }
    }
}
