using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.Business.Services
{
    public class DocumentCatalogItem
    {
        public int ItemNumber { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public RequirementStatus DefaultRequirement { get; set; }
        public string Hint { get; set; } = string.Empty;
        public string[] AcceptedExtensions { get; set; } = new[] { ".pdf", ".jpg", ".jpeg", ".png" };
    }

    public static class DocumentCatalog
    {
        public const string TRADE_LICENCE = "TRADE_LICENCE";
        public const string CERT_INCORPORATION = "CERT_INCORPORATION";
        public const string VAT_CERTIFICATE = "VAT_CERTIFICATE";
        public const string CORP_TAX_EVIDENCE = "CORP_TAX_EVIDENCE";
        public const string REP_ID_COPY = "REP_ID_COPY";
        public const string PROOF_OF_AUTHORITY = "PROOF_OF_AUTHORITY";
        public const string BUSINESS_ADDRESS_EVIDENCE = "BUSINESS_ADDRESS_EVIDENCE";
        public const string BANK_ACCOUNT_EVIDENCE = "BANK_ACCOUNT_EVIDENCE";
        public const string UAE_BANK_CONFIRMATION = "UAE_BANK_CONFIRMATION";
        public const string PRODUCT_CATALOGUE = "PRODUCT_CATALOGUE";
        public const string OTHER_SUPPORTING = "OTHER_SUPPORTING";

        public static readonly IReadOnlyList<DocumentCatalogItem> Items = new List<DocumentCatalogItem>
        {
            new DocumentCatalogItem
            {
                ItemNumber = 1,
                Code = TRADE_LICENCE,
                Title = "Valid Trade / Commercial Licence",
                DefaultRequirement = RequirementStatus.Required,
                Hint = "Current and valid commercial or trade licence issued by DED, Free Zone, or competent authority."
            },
            new DocumentCatalogItem
            {
                ItemNumber = 2,
                Code = CERT_INCORPORATION,
                Title = "Certificate of Incorporation / constitutional evidence, where applicable",
                DefaultRequirement = RequirementStatus.Conditional,
                Hint = "Certificate of incorporation, memorandum of association (MOA), or articles of association (AOA)."
            },
            new DocumentCatalogItem
            {
                ItemNumber = 3,
                Code = VAT_CERTIFICATE,
                Title = "VAT Registration Certificate, if VAT registered",
                DefaultRequirement = RequirementStatus.Conditional,
                Hint = "Official Federal Tax Authority (FTA) VAT registration certificate displaying TRN."
            },
            new DocumentCatalogItem
            {
                ItemNumber = 4,
                Code = CORP_TAX_EVIDENCE,
                Title = "Corporate Tax Registration / TIN evidence",
                DefaultRequirement = RequirementStatus.Conditional,
                Hint = "FTA Corporate Tax registration certificate or official tax confirmation document."
            },
            new DocumentCatalogItem
            {
                ItemNumber = 5,
                Code = REP_ID_COPY,
                Title = "Authorised Representative Emirates ID or passport copy",
                DefaultRequirement = RequirementStatus.Conditional,
                Hint = "Emirates ID (both sides) or passport copy of primary authorised company representative / CEO."
            },
            new DocumentCatalogItem
            {
                ItemNumber = 6,
                Code = PROOF_OF_AUTHORITY,
                Title = "Proof of authority of representative",
                DefaultRequirement = RequirementStatus.Required,
                Hint = "Power of Attorney (POA), notarised Board Resolution, or MOA extract showing signatory rights."
            },
            new DocumentCatalogItem
            {
                ItemNumber = 7,
                Code = BUSINESS_ADDRESS_EVIDENCE,
                Title = "Evidence of business address / place of business",
                DefaultRequirement = RequirementStatus.Required,
                Hint = "Ejari certificate, tenancy contract, title deed, or utility bill in company name."
            },
            new DocumentCatalogItem
            {
                ItemNumber = 8,
                Code = BANK_ACCOUNT_EVIDENCE,
                Title = "Bank account evidence",
                DefaultRequirement = RequirementStatus.Required,
                Hint = "Bank account confirmation letter, cancelled cheque, or bank statement showing company name and IBAN."
            },
            new DocumentCatalogItem
            {
                ItemNumber = 9,
                Code = UAE_BANK_CONFIRMATION,
                Title = "Authorised UAE bank confirmation, where enhanced verification applies",
                DefaultRequirement = RequirementStatus.Conditional,
                Hint = "Written bank confirmation under FTA Decision No. 13 of 2026."
            },
            new DocumentCatalogItem
            {
                ItemNumber = 10,
                Code = PRODUCT_CATALOGUE,
                Title = "Product / service catalogue or business profile, where available",
                DefaultRequirement = RequirementStatus.Conditional,
                Hint = "Company presentation, product catalogue, or brochure outlining core offerings."
            },
            new DocumentCatalogItem
            {
                ItemNumber = 11,
                Code = OTHER_SUPPORTING,
                Title = "Other supporting documents requested by recipient",
                DefaultRequirement = RequirementStatus.Conditional,
                Hint = "Any additional documentation specifically requested by Safari Hypermarket review team."
            }
        };

        public static DocumentCatalogItem? GetByCode(string code) =>
            Items.FirstOrDefault(i => string.Equals(i.Code, code, StringComparison.OrdinalIgnoreCase));
    }
}
