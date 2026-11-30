using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.Business.Services
{
    public interface IDocumentRequirementService
    {
        Task<Dictionary<string, bool>> EvaluateRequirementsAsync(int supplierId, CancellationToken cancellationToken = default);
        Dictionary<string, bool> EvaluateRequirements(
            Supplier supplier,
            SupplierLegalInformation? legalInfo,
            SupplierBusinessProfile? businessProfile,
            SupplierEnhancedVerification? enhancedVerification,
            IEnumerable<SupplierRepresentative> representatives);
    }

    public class DocumentRequirementService : IDocumentRequirementService
    {
        private readonly AppDbContext _context;

        public DocumentRequirementService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Dictionary<string, bool>> EvaluateRequirementsAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            var supplier = await _context.Suppliers
                .AsNoTracking()
                .Include(s => s.LegalInformation)
                .Include(s => s.BusinessProfile)
                .Include(s => s.EnhancedVerification)
                .Include(s => s.Representatives)
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            return EvaluateRequirements(
                supplier,
                supplier.LegalInformation,
                supplier.BusinessProfile,
                supplier.EnhancedVerification,
                supplier.Representatives);
        }

        public Dictionary<string, bool> EvaluateRequirements(
            Supplier supplier,
            SupplierLegalInformation? legalInfo,
            SupplierBusinessProfile? businessProfile,
            SupplierEnhancedVerification? enhancedVerification,
            IEnumerable<SupplierRepresentative> representatives)
        {
            var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

            // Item 1: TRADE_LICENCE -> Always required
            result[DocumentCatalog.TRADE_LICENCE] = true;

            // Item 2: CERT_INCORPORATION -> Required if A1 Certificate of Incorporation Number is filled
            bool certReq = !string.IsNullOrWhiteSpace(legalInfo?.CertificateOfIncorporationNumber);
            result[DocumentCatalog.CERT_INCORPORATION] = certReq;

            // Item 3: VAT_CERTIFICATE -> Required if A1 VAT registered is true or TRN is present
            bool vatReq = legalInfo != null && (legalInfo.IsVatRegistered || !string.IsNullOrWhiteSpace(legalInfo.VatRegistrationNumber));
            result[DocumentCatalog.VAT_CERTIFICATE] = vatReq;

            // Item 4: CORP_TAX_EVIDENCE -> Required if A1 Corporate Tax / TIN is filled
            bool taxReq = !string.IsNullOrWhiteSpace(legalInfo?.CorporateTaxNumber);
            result[DocumentCatalog.CORP_TAX_EVIDENCE] = taxReq;

            // Item 5: REP_ID_COPY -> Required when Section B has CEO / CompanyHeadCeo row or representative present
            bool repReq = representatives.Any(r => r.RoleType == RepresentativeRole.CompanyHeadCeo && !string.IsNullOrWhiteSpace(r.Name));
            result[DocumentCatalog.REP_ID_COPY] = repReq;

            // Item 6: PROOF_OF_AUTHORITY -> Always required
            result[DocumentCatalog.PROOF_OF_AUTHORITY] = true;

            // Item 7: BUSINESS_ADDRESS_EVIDENCE -> Always required
            result[DocumentCatalog.BUSINESS_ADDRESS_EVIDENCE] = true;

            // Item 8: BANK_ACCOUNT_EVIDENCE -> Always required
            result[DocumentCatalog.BANK_ACCOUNT_EVIDENCE] = true;

            // Item 9: UAE_BANK_CONFIRMATION -> Required if Section F threshold met or bank confirmation attached is Yes
            bool uaeBankReq = false;
            if (enhancedVerification != null)
            {
                if (enhancedVerification.Threshold375kMet == YesNoNaOption.Yes ||
                    enhancedVerification.UaeBankConfirmationAttached == YesNoNaOption.Yes)
                {
                    uaeBankReq = true;
                }
            }
            result[DocumentCatalog.UAE_BANK_CONFIRMATION] = uaeBankReq;

            // Item 10: PRODUCT_CATALOGUE -> Optional (always false for isRequiredNow)
            result[DocumentCatalog.PRODUCT_CATALOGUE] = false;

            // Item 11: OTHER_SUPPORTING -> Required if Section D third-party payment is Yes, or status is AdditionalInformationRequired
            bool otherReq = false;
            if (businessProfile?.UsesThirdPartyPaymentAccounts == true || supplier.OverallStatus == OverallStatus.AdditionalInformationRequired)
            {
                otherReq = true;
            }
            result[DocumentCatalog.OTHER_SUPPORTING] = otherReq;

            return result;
        }
    }
}
