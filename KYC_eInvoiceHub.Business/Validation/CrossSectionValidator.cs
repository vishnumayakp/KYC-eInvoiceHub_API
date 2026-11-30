using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;

namespace KYC_eInvoiceHub.Business.Validation
{
    public class CrossSectionIssue
    {
        public string SectionCode { get; set; } = string.Empty;
        public string FieldName { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    public class CrossSectionResult
    {
        public List<CrossSectionIssue> Errors { get; set; } = new();
        public List<CrossSectionIssue> Warnings { get; set; } = new();

        public bool IsValid => Errors.Count == 0;
    }

    /// <summary>
    /// Pure, stateless cross-section consistency checks.
    /// All public methods accept nullable DTOs (not yet saved sections are null).
    /// </summary>
    public static class CrossSectionValidator
    {
        /// <summary>
        /// Runs all cross-section rules.
        /// <paramref name="isSubmission"/> = true promotes TRN mismatch from warning to error.
        /// </summary>
        public static CrossSectionResult Validate(
            SectionA1Dto? a1,
            SectionA3Dto? a3,
            SectionDDto? d,
            SectionEDto? e,
            SectionFDto? f,
            IReadOnlyList<string> uploadedDocumentTypeCodes,
            bool isSubmission = false)
        {
            var result = new CrossSectionResult();

            // ── 1. A1 TRN == A3 Seller Tax Identifier ─────────────────────────
            if (a1 != null && a3 != null)
            {
                var trn1 = a1.VatRegistrationNumber?.Trim();
                var trn3 = a3.SellerTaxIdentifierTrn?.Trim();

                if (!string.IsNullOrWhiteSpace(trn1) && !string.IsNullOrWhiteSpace(trn3))
                {
                    if (!string.Equals(trn1, trn3, StringComparison.OrdinalIgnoreCase))
                    {
                        var issue = new CrossSectionIssue
                        {
                            SectionCode = "A3",
                            FieldName = "SellerTaxIdentifierTrn",
                            Message = "Seller Tax Identifier (A3) must match the VAT/TRN number in Section A1."
                        };

                        if (isSubmission)
                            result.Errors.Add(issue);
                        else
                            result.Warnings.Add(issue);
                    }
                }
            }

            // ── 2. VAT registered → TRN required in A1 AND A3 ────────────────
            if (a1 != null && a1.IsVatRegistered)
            {
                if (string.IsNullOrWhiteSpace(a1.VatRegistrationNumber))
                {
                    result.Errors.Add(new CrossSectionIssue
                    {
                        SectionCode = "A1",
                        FieldName = "VatRegistrationNumber",
                        Message = "UAE TRN is required in Section A1 when VAT registered."
                    });
                }

                if (a3 != null && string.IsNullOrWhiteSpace(a3.SellerTaxIdentifierTrn))
                {
                    result.Errors.Add(new CrossSectionIssue
                    {
                        SectionCode = "A3",
                        FieldName = "SellerTaxIdentifierTrn",
                        Message = "Seller Tax Identifier (TRN) is required in Section A3 when VAT registered."
                    });
                }
            }

            // ── 3. A3 Legal Name should match A1 Legal Name (warning only) ────
            if (a1 != null && a3 != null)
            {
                if (!string.IsNullOrWhiteSpace(a1.LegalName) &&
                    !string.IsNullOrWhiteSpace(a3.SupplierLegalNameForEInvoicing) &&
                    !string.Equals(
                        a1.LegalName.Trim(), a3.SupplierLegalNameForEInvoicing.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    result.Warnings.Add(new CrossSectionIssue
                    {
                        SectionCode = "A3",
                        FieldName = "SupplierLegalNameForEInvoicing",
                        Message = "Legal Name for e-Invoicing (A3) does not match Legal Name in Section A1. Please verify."
                    });
                }
            }

            // ── 4. Section F bank confirmation = Yes → Section G item 9 uploaded ──
            if (f != null)
            {
                var bankConfirm = f.UaeBankConfirmationAttached;
                if (string.Equals(bankConfirm, "Yes", StringComparison.OrdinalIgnoreCase))
                {
                    if (!uploadedDocumentTypeCodes.Contains("UAE_BANK_CONFIRMATION", StringComparer.OrdinalIgnoreCase))
                    {
                        result.Errors.Add(new CrossSectionIssue
                        {
                            SectionCode = "G",
                            FieldName = "UAE_BANK_CONFIRMATION",
                            Message = "UAE Bank Account Confirmation Letter (Section G, item 9) must be uploaded when bank confirmation is marked Yes in Section F."
                        });
                    }
                }
            }

            // ── 5. Section D third-party payment = Yes → Section G item 11 uploaded ──
            if (d != null && d.UsesThirdPartyPaymentAccounts)
            {
                if (!uploadedDocumentTypeCodes.Contains("OTHER_SUPPORTING", StringComparer.OrdinalIgnoreCase))
                {
                    result.Errors.Add(new CrossSectionIssue
                    {
                        SectionCode = "G",
                        FieldName = "OTHER_SUPPORTING",
                        Message = "Supporting documentation (Section G, item 11) must be uploaded when third-party payment accounts are used (Section D)."
                    });
                }
            }

            // ── 6. Section E Bank Country UAE but non-AE IBAN ─────────────────
            if (e != null)
            {
                var bankCountry = e.BankCountry?.Trim().ToUpperInvariant();
                if (bankCountry == "AE")
                {
                    var iban = e.IBAN?.Replace(" ", "").ToUpperInvariant() ?? "";
                    if (!string.IsNullOrWhiteSpace(iban) && iban != "N/A")
                    {
                        if (!iban.StartsWith("AE", StringComparison.OrdinalIgnoreCase))
                        {
                            result.Errors.Add(new CrossSectionIssue
                            {
                                SectionCode = "E",
                                FieldName = "IBAN",
                                Message = "When Bank Country is UAE, the IBAN must be a UAE IBAN starting with 'AE'."
                            });
                        }
                    }
                }
            }

            return result;
        }
    }
}
