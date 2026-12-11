using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.Business.Services.Export;
using KYC_eInvoiceHub.Business.Validation;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KYC_eInvoiceHub.Tests
{
    public class Section13aExcelExportTests : IClassFixture<FormApiFactory>
    {
        private readonly FormApiFactory _factory;

        public Section13aExcelExportTests(FormApiFactory factory)
        {
            _factory = factory;
        }

        private sealed class CapturingLogger<T> : ILogger<T>
        {
            public List<string> Messages { get; } = new();
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                Messages.Add(formatter(state, exception));
            }
        }

        private static async Task<(Supplier Supplier, AdminUser Admin)> SeedFullSupplierAsync(
            AppDbContext db,
            OverallStatus status,
            string? codeOverride = null,
            bool withFormulaInjection = false)
        {
            var tag = Guid.NewGuid().ToString("N")[..8];
            var admin = new AdminUser
            {
                Username = $"adm_ex_{tag}",
                Email = $"adm_{tag}@safari.ae",
                PasswordHash = "x",
                IsActive = true
            };
            db.AdminUsers.Add(admin);

            var supplier = new Supplier
            {
                SupplierCode = codeOverride ?? $"SUP-{tag.ToUpperInvariant()}",
                Username = $"sup_ex_{tag}",
                Email = $"secret_{tag}@example.ae",
                PasswordHash = "x",
                IsDefaultPassword = false,
                IsActive = true,
                OverallStatus = status,
                SubmittedAt = status == OverallStatus.Draft ? null : new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc)
            };
            db.Suppliers.Add(supplier);
            await db.SaveChangesAsync();

            var legalName = withFormulaInjection ? "=CMD|' /C calc'!A0" : $"Al Noor Trading LLC {tag}";
            var tradingName = withFormulaInjection ? "+1+1" : "Al Noor Foods";
            var repName = withFormulaInjection ? "@SUM(1,2)" : "Ahmed Al Mansoori";
            var detailsText = withFormulaInjection ? "-2+3" : "Verified Dubai warehouse";

            db.SupplierHeaderInformation.Add(new SupplierHeaderInformation
            {
                SupplierId = supplier.SupplierId,
                SupplierName = legalName,
                DateSubmitted = supplier.SubmittedAt,
                RecipientCustomer = "Safari Hypermarket LLC",
                SupplierReferenceCode = supplier.SupplierCode
            });

            db.SupplierLegalInformation.Add(new SupplierLegalInformation
            {
                SupplierId = supplier.SupplierId,
                LegalName = legalName,
                TradingName = tradingName,
                LegalForm = "LLC",
                CountryOfIncorporation = "United Arab Emirates",
                TradeLicenceNumber = "00123456",
                LicenceIssuingAuthority = "DED Dubai",
                LicenceIssueDate = new DateTime(2024, 1, 15),
                LicenceExpiryDate = new DateTime(2027, 1, 14),
                CertificateOfIncorporationNumber = "00998877",
                CorporateTaxNumber = "001002003004005",
                IsVatRegistered = true,
                VatRegistrationNumber = "001002345678901",
                Website = "https://alnoor.ae",
                MainTelephoneNumber = "0097142223344",
                GeneralEmailAddress = $"general_{tag}@alnoor.ae"
            });

            db.SupplierAddressInformation.Add(new SupplierAddressInformation
            {
                SupplierId = supplier.SupplierId,
                RegisteredAddress = "Plot 12, Al Quoz Industrial Area 3, Dubai, UAE",
                IsActualSameAsRegistered = true,
                ActualPlaceOfBusiness = "Plot 12, Al Quoz Industrial Area 3, Dubai, UAE",
                AddressLine1 = "Plot 12, Al Quoz",
                AddressLine2 = "Building B",
                City = "Dubai",
                EmirateStateProvince = "Dubai",
                Country = "United Arab Emirates",
                PostalCode = "00000",
                POBox = "012345"
            });

            db.SupplierEInvoiceInformation.Add(new SupplierEInvoiceInformation
            {
                SupplierId = supplier.SupplierId,
                SupplierLegalNameForEInvoicing = legalName,
                SellerTaxIdentifierTrn = "001002345678901",
                SellerElectronicAddress = "0190:001002345678901",
                ElectronicAddressSchemeId = "0190",
                LegalRegistrationIdentifier = "00123456",
                LegalRegistrationIdentifierType = "TL",
                CountryCode = "AE",
                EmirateSubdivisionCode = "AE-DU",
                PreferredEInvoicingContactEmail = $"einvoice_{tag}@alnoor.ae",
                ErpAccountingSystemUsed = "SAP Business One",
                EInvoicingServiceProvider = "Flick Network",
                PeppolIdEndpointDetails = "0190:001002345678901"
            });

            db.SupplierRepresentatives.AddRange(
                new SupplierRepresentative { SupplierId = supplier.SupplierId, RoleType = RepresentativeRole.CompanyHeadCeo, Name = repName, Email = $"ceo_{tag}@alnoor.ae", Phone = "00971501112233" },
                new SupplierRepresentative { SupplierId = supplier.SupplierId, RoleType = RepresentativeRole.SalesManager, Name = "Rashid Khan", Email = $"sm_{tag}@alnoor.ae", Phone = "00971502223344" },
                new SupplierRepresentative { SupplierId = supplier.SupplierId, RoleType = RepresentativeRole.SalesSupervisor, Name = "Nadia Hassan", Email = $"ss_{tag}@alnoor.ae", Phone = "00971503334455" },
                new SupplierRepresentative { SupplierId = supplier.SupplierId, RoleType = RepresentativeRole.SalesMan, Name = "Bilal Omar", Email = $"sman_{tag}@alnoor.ae", Phone = "00971504445566" },
                new SupplierRepresentative { SupplierId = supplier.SupplierId, RoleType = RepresentativeRole.PoPurchase, Name = string.Empty, Email = $"po_{tag}@alnoor.ae", Phone = string.Empty },
                new SupplierRepresentative { SupplierId = supplier.SupplierId, RoleType = RepresentativeRole.AccountsDepartment, Name = string.Empty, Email = $"acc_{tag}@alnoor.ae", Phone = string.Empty }
            );

            db.SupplierRiskInformation.Add(new SupplierRiskInformation
            {
                SupplierId = supplier.SupplierId,
                IsActualPlaceCompatible = true,
                ActualPlaceCompatibleDetails = detailsText,
                CanBeVerified = true,
                CanBeVerifiedDetails = "Site visit welcome",
                ChangedAddressMoreThanTwice = false,
                ChangedAddressDetails = "None",
                ChangedKeyEmployeesMoreThanTwice = false,
                ChangedKeyEmployeesDetails = "Stable leadership",
                DisproportionateTransactions = false,
                DisproportionateTransactionsDetails = "Aligned with history",
                CommercialExplanation = "All risk indicators are clear."
            });

            db.SupplierBusinessProfiles.Add(new SupplierBusinessProfile
            {
                SupplierId = supplier.SupplierId,
                NatureOfBusiness = "FMCG Wholesale Distribution",
                MainProductsServices = "Dry Groceries & Beverages",
                MainBusinessActivities = "Import and Wholesale",
                ExpectedAnnualTransactionValue = 1250000m,
                ExpectedTransactionFrequency = "Monthly",
                CurrencyNormallyUsed = "AED",
                MainCountriesOfOperation = "UAE, Oman",
                ActsAsIntermediary = false,
                IntermediaryCommercialReason = null,
                UsesThirdPartyPaymentAccounts = false,
                ThirdPartyPaymentExplanation = null
            });

            db.SupplierBankInformation.Add(new SupplierBankInformation
            {
                SupplierId = supplier.SupplierId,
                BankName = "Emirates NBD",
                BankCountry = "United Arab Emirates",
                AccountHolderName = legalName,
                IBAN = "AE070331234567890123456",
                AccountNumber = "001234567890",
                SwiftBic = "EBILAEADXXX",
                Currency = "AED",
                BelongsToSupplierForBusiness = true
            });

            db.SupplierEnhancedVerification.Add(new SupplierEnhancedVerification
            {
                SupplierId = supplier.SupplierId,
                Threshold375kMet = YesNoNaOption.Yes,
                UaeBankConfirmationAttached = YesNoNaOption.No,
                PublicWebsiteAvailable = YesNoNaOption.NotApplicable,
                ClientReferencesAvailable = YesNoNaOption.ToBeAssessedByRecipient,
                PublicInfoReviewed = YesNoNaOption.Yes,
                AdverseInfoIdentified = YesNoNaOption.No
            });

            db.SupplierDocuments.Add(new SupplierDocument
            {
                SupplierId = supplier.SupplierId,
                DocumentTypeCode = DocumentCatalog.TRADE_LICENCE,
                DocumentName = "Valid Trade / Commercial Licence",
                RequirementStatus = RequirementStatus.Required,
                FileName = "trade_licence_secret.pdf",
                StoredFilePath = $@"C:\secret_storage\{Guid.NewGuid()}\tl.pdf",
                ContentType = "application/pdf",
                FileSizeBytes = 2048,
                UploadStatus = UploadStatus.Uploaded,
                UploadedAt = new DateTime(2026, 11, 19, 8, 0, 0, DateTimeKind.Utc)
            });

            db.SupplierDeclarations.Add(new SupplierDeclaration
            {
                SupplierId = supplier.SupplierId,
                ConfirmTrueAccurate = true,
                UndertakeNotifyChanges = true,
                UnderstandComplianceUse = true,
                AuthorisedSignatoryName = repName,
                Designation = "Managing Director",
                DeclarationDate = new DateTime(2026, 11, 20),
                SignatureFilePath = $@"C:\secret_storage\{Guid.NewGuid()}\sig.png",
                CompanyStampFilePath = string.Empty
            });

            db.SupplierInternalVerifications.Add(new SupplierInternalVerification
            {
                SupplierId = supplier.SupplierId,
                SupplierCategory = "Tier 1 FMCG",
                StandardVerificationCompleted = true,
                EnhancedVerificationRequired = true,
                TradeLicenceVerified = true,
                TrnVerified = TriStateOption.Yes,
                AddressVerified = true,
                AuthorisedRepresentativeVerified = true,
                BankDetailsVerified = true,
                SupportingDocumentsComplete = true,
                PublicSourceReviewCompleted = TriStateOption.NA,
                SupplierApproved = status == OverallStatus.Approved,
                AdditionalInformationRequired = false,
                AdditionalInformationDetails = "Internal compliance note only",
                ReferredForTaxComplianceReview = false,
                PreparedBy = "Compliance Analyst",
                ReviewedBy = "Finance Manager",
                ApprovedBy = "Compliance Head",
                ReviewDate = new DateTime(2026, 11, 21),
                NextReviewDate = new DateTime(2027, 11, 21),
                UpdatedByAdminId = admin.AdminUserId
            });

            db.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplier.SupplierId,
                Action = "FormSubmitted",
                PreviousStatus = "Draft",
                NewStatus = status.ToString(),
                PerformedByRole = "Supplier",
                PerformedByUserId = supplier.SupplierId,
                Remarks = $"KYC-2026-{tag.ToUpperInvariant()}",
                CreatedAt = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc)
            });

            await db.SaveChangesAsync();
            return (supplier, admin);
        }

        [Fact]
        public async Task SupplierWorkbook_HasExactlyOneSheet_AndAdminWorkbook_HasTwoSheetsWithRedSectionI()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var svc = scope.ServiceProvider.GetRequiredService<IExcelExportService>();
            var (supplier, admin) = await SeedFullSupplierAsync(db, OverallStatus.FormSubmitted);

            // Supplier audience -> strictly 1 sheet: "KYC Form"
            var supResult = await svc.BuildSupplierWorkbookAsync(supplier.SupplierId, ExportAudience.Supplier);
            using (var wb = new XLWorkbook(new MemoryStream(supResult.Content)))
            {
                Assert.Single(wb.Worksheets);
                Assert.Equal(ExcelExportDefaults.KycFormSheetName, wb.Worksheets.First().Name);
                Assert.Equal(ExcelExportDefaults.WorkbookAuthor, wb.Properties.Author);
                Assert.All(wb.Worksheets, ws => Assert.Equal(XLWorksheetVisibility.Visible, ws.Visibility));
            }

            // Admin audience -> strictly 2 sheets: "KYC Form" and "Section I (Admin)" (red tab)
            var admResult = await svc.BuildSupplierWorkbookAsync(supplier.SupplierId, ExportAudience.Admin, admin.AdminUserId);
            using (var wb = new XLWorkbook(new MemoryStream(admResult.Content)))
            {
                Assert.Equal(2, wb.Worksheets.Count);
                Assert.Equal(
                    new[] { ExcelExportDefaults.KycFormSheetName, ExcelExportDefaults.SectionIAdminSheetName },
                    wb.Worksheets.Select(w => w.Name).ToArray());

                var secI = wb.Worksheet(ExcelExportDefaults.SectionIAdminSheetName);
                Assert.Equal(XLColor.FromHtml(ExcelExportDefaults.AdminRedFillHex), secI.TabColor);
                Assert.Equal("SECTION I - INTERNAL USE BY RECIPIENT", secI.Cell(1, 1).GetString());
                Assert.Equal("FOR INTERNAL USE ONLY", secI.Cell(2, 1).GetString());

                var colA = secI.Column(1).CellsUsed().Select(c => c.GetString()).ToList();
                Assert.Contains("Supplier Category", colA);
                Assert.Contains("Standard Verification Completed", colA);
                Assert.Contains("TRN Verified", colA);
                Assert.Contains("Internal Review & Approval", colA);
                Assert.Contains("Prepared By", colA);
                Assert.Contains("Next Review Date", colA);
            }
        }

        [Fact]
        public async Task KycFormSheet_RowOrder_Prefixes_Checkboxes_SectionB_SectionC_DataTyping_AndPrintSetup_MatchPdfLayout()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var svc = scope.ServiceProvider.GetRequiredService<IExcelExportService>();
            var (supplier, admin) = await SeedFullSupplierAsync(db, OverallStatus.Approved);

            var result = await svc.BuildSupplierWorkbookAsync(supplier.SupplierId, ExportAudience.Admin, admin.AdminUserId);

            // Save sample files for manual inspection in docs/samples/
            var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
            var samplesDir = Path.Combine(repoRoot, "docs", "samples");
            Directory.CreateDirectory(samplesDir);
            await File.WriteAllBytesAsync(Path.Combine(samplesDir, "SupplierKYC_Sample_Export.xlsx"), result.Content);

            var supOnly = await svc.BuildSupplierWorkbookAsync(supplier.SupplierId, ExportAudience.Supplier);
            await File.WriteAllBytesAsync(Path.Combine(samplesDir, "SupplierKYC_Supplier_Sample.xlsx"), supOnly.Content);

            using var wb = new XLWorkbook(new MemoryStream(result.Content));
            var ws = wb.Worksheet(ExcelExportDefaults.KycFormSheetName);

            // Layout & print setup
            Assert.False(ws.ShowGridLines);
            Assert.Equal(ExcelExportDefaults.ColAWidth, ws.Column(1).Width);
            Assert.Equal(ExcelExportDefaults.ColBWidth, ws.Column(2).Width);
            Assert.Equal(XLPaperSize.A4Paper, ws.PageSetup.PaperSize);
            Assert.Equal(XLPageOrientation.Portrait, ws.PageSetup.PageOrientation);
            Assert.Equal(1, ws.PageSetup.PagesWide);

            var colAValues = ws.Column(1).CellsUsed().Select(c => c.GetString()).ToList();

            // Assert exact section bar order matching PDF template
            var expectedBars = new[]
            {
                "SAFARI HYPERMARKET LLC",
                "SUPPLIER KYC & UAE e-INVOICING DATA COLLECTION TEMPLATE",
                "SECTION A - SUPPLIER MASTER & E-INVOICING INFORMATION",
                "A1. Supplier Legal Information",
                "A2. Registered and Business Address",
                "A3. UAE e-Invoicing Information",
                "SECTION B - AUTHORISED REPRESENTATIVE INFORMATION",
                "SECTION C - BUSINESS PREMISES & RISK INFORMATION",
                "Explanation of Risk Indicators",
                "SECTION D - BUSINESS & TRANSACTION PROFILE",
                "SECTION E - BANK INFORMATION",
                "SECTION F - ENHANCED VERIFICATION INFORMATION",
                "SECTION G - DOCUMENTS TO BE ATTACHED",
                "SECTION H - SUPPLIER DECLARATION & CONSENT"
            };
            int lastIdx = -1;
            foreach (var bar in expectedBars)
            {
                var idx = colAValues.IndexOf(bar);
                Assert.True(idx > lastIdx, $"Expected '{bar}' after index {lastIdx}, found at {idx}.");
                lastIdx = idx;
            }

            // Draft line absent on submitted form
            Assert.DoesNotContain("DRAFT - not submitted", colAValues);

            // Helper to find row by Col A text
            IXLRow FindRow(string label) => ws.RowsUsed().First(r => r.Cell(1).GetString() == label);

            // Mandatory / Conditional prefixes match SectionFieldMetadata
            Assert.Equal(SectionFieldMetadata.FormatLabel("A1.LegalName", "Legal Name"), FindRow("[MANDATORY] Legal Name").Cell(1).GetString());
            Assert.Equal(SectionFieldMetadata.FormatLabel("A1.TradingName", "Trading Name"), FindRow("[CONDITIONAL] Trading Name").Cell(1).GetString());
            Assert.Equal(SectionFieldMetadata.FormatLabel("E.Iban", "IBAN"), FindRow("[MANDATORY] IBAN").Cell(1).GetString());
            Assert.Equal(SectionFieldMetadata.FormatLabel("E.AccountNumber", "Account Number, where applicable"), FindRow("[CONDITIONAL] Account Number, where applicable").Cell(1).GetString());

            // Real Excel dates (dd-MMM-yyyy, left aligned)
            var issueDateCell = FindRow("[MANDATORY] Licence Issue Date").Cell(2);
            Assert.Equal(XLDataType.DateTime, issueDateCell.DataType);
            Assert.Equal(ExcelExportDefaults.DateFormat, issueDateCell.Style.DateFormat.Format);
            Assert.Equal(XLAlignmentHorizontalValues.Left, issueDateCell.Style.Alignment.Horizontal);

            // Annual transaction value numeric with AED format, left aligned
            var annualCell = FindRow("[MANDATORY] Expected Annual Transaction Value with Customer").Cell(2);
            Assert.Equal(XLDataType.Number, annualCell.DataType);
            Assert.Equal(1250000d, annualCell.GetDouble());
            Assert.Equal(ExcelExportDefaults.AedCurrencyFormat, annualCell.Style.NumberFormat.Format);
            Assert.Equal(XLAlignmentHorizontalValues.Left, annualCell.Style.Alignment.Horizontal);

            // Leading-zero TRN, Licence, Phone, Account Number as TEXT; IBAN grouped by 4
            var trnCell = FindRow("[CONDITIONAL] VAT Registration Number / TRN, where applicable").Cell(2);
            Assert.Equal(XLDataType.Text, trnCell.DataType);
            Assert.Equal("001002345678901", trnCell.GetString());

            var licenceCell = FindRow("[MANDATORY] Trade / Commercial Licence Number").Cell(2);
            Assert.Equal("00123456", licenceCell.GetString());

            var ibanCell = FindRow("[MANDATORY] IBAN").Cell(2);
            Assert.Equal(XLDataType.Text, ibanCell.DataType);
            Assert.Equal("AE07 0331 2345 6789 0123 456", ibanCell.GetString());

            var acctCell = FindRow("[CONDITIONAL] Account Number, where applicable").Cell(2);
            Assert.Equal("001234567890", acctCell.GetString());

            // Yes/No checkboxes
            Assert.Equal("☒ Yes   ☐ No", FindRow("[MANDATORY] Is the actual place of business the same as the registered address?").Cell(2).GetString());
            Assert.Equal("☐ Yes   ☒ No", FindRow("[MANDATORY] Whether Supplier Acts as an Intermediary").Cell(2).GetString());

            // Section B: 4 full roles with NAME:, EMAIL:, PHONE: + PO & Accounts email rows
            Assert.Contains("AUTHORIZED COMPANY HEAD / CEO OF THE COMPANY (MANDATORY)", colAValues);
            Assert.Contains("SALES MANAGER (MANDATORY)", colAValues);
            Assert.Contains("SALES SUPERVISOR [MANDATORY]", colAValues);
            Assert.Contains("SALES MAN [MANDATORY]", colAValues);
            Assert.Equal(4, colAValues.Count(v => v == "NAME:"));
            Assert.Equal(4, colAValues.Count(v => v == "EMAIL:"));
            Assert.Equal(4, colAValues.Count(v => v == "PHONE:"));
            Assert.Contains("PO & PURCHASE EMAIL", colAValues);
            Assert.Contains("ACCOUNTS DEPARTMENT EMAIL", colAValues);

            // Section C: ticked Yes/No + Details line
            var riskCell = FindRow("Supplier has an actual place of business compatible with its activities.").Cell(2).GetString();
            Assert.Contains("☒ Yes   ☐ No", riskCell);
            Assert.Contains("\nDetails: Verified Dubai warehouse", riskCell);

            // Section F: all 4 options with chosen one ticked
            Assert.Equal("☒ Yes   ☐ No   ☐ Not Applicable   ☐ To Be Assessed by Recipient",
                FindRow("AED 375,000 threshold met / expected to be met").Cell(2).GetString());
            Assert.Equal("☐ Yes   ☒ No   ☐ Not Applicable   ☐ To Be Assessed by Recipient",
                FindRow("Written confirmation from an authorised UAE bank attached").Cell(2).GetString());
            Assert.Equal("☐ Yes   ☐ No   ☒ Not Applicable   ☐ To Be Assessed by Recipient",
                FindRow("Public website / business profile available").Cell(2).GetString());
            Assert.Equal("☐ Yes   ☐ No   ☐ Not Applicable   ☒ To Be Assessed by Recipient",
                FindRow("Client / customer references or recommendations available, where applicable").Cell(2).GetString());

            // Section G: ticked/unticked checkbox + document name, metadata only (no file name or path)
            Assert.Contains("☒ Valid Trade / Commercial Licence", colAValues);
            Assert.Contains("☐ Bank account evidence", colAValues);
            Assert.Equal("Required", FindRow("☒ Valid Trade / Commercial Licence").Cell(2).GetString());
            Assert.Equal("Conditional - provide only where applicable",
                FindRow("☐ VAT Registration Certificate, if VAT registered").Cell(2).GetString());

            // Section H: signature/stamp as text only ("Uploaded" / "Not uploaded")
            Assert.Equal("Uploaded", FindRow("[MANDATORY] Signature").Cell(2).GetString());
            Assert.Equal("Not uploaded", FindRow("[MANDATORY] Company Stamp").Cell(2).GetString());
        }

        [Fact]
        public async Task DraftSupplierWorkbook_ContainsDraftBanner_AndNoSectionI_AdminName_Path_Guid_OrFormulas()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var svc = scope.ServiceProvider.GetRequiredService<IExcelExportService>();
            var (supplier, admin) = await SeedFullSupplierAsync(db, OverallStatus.Draft, withFormulaInjection: true);

            var result = await svc.BuildSupplierWorkbookAsync(supplier.SupplierId, ExportAudience.Supplier);
            using var wb = new XLWorkbook(new MemoryStream(result.Content));

            Assert.Single(wb.Worksheets);
            var ws = wb.Worksheet(ExcelExportDefaults.KycFormSheetName);
            Assert.Equal("DRAFT - not submitted", ws.Cell(4, 1).GetString());

            var guidRegex = new Regex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
            var forbidden = new[]
            {
                "SECTION I", "FOR INTERNAL USE ONLY", "Supplier Category", "Standard Verification Completed",
                "Tier 1 FMCG", "Internal compliance note only", admin.Username, "secret_storage", "trade_licence_secret.pdf"
            };

            foreach (var cell in ws.CellsUsed())
            {
                Assert.False(cell.HasFormula, $"Cell {cell.Address} must never contain a formula.");
                var text = cell.GetString();
                foreach (var bad in forbidden)
                {
                    Assert.DoesNotContain(bad, text, StringComparison.OrdinalIgnoreCase);
                }
                Assert.DoesNotMatch(guidRegex, text);
            }

            // Formula-injection values neutralized as text (quote-prefixed, never a formula)
            var legalCell = ws.RowsUsed().First(r => r.Cell(1).GetString() == "[MANDATORY] Legal Name").Cell(2);
            Assert.Equal(XLDataType.Text, legalCell.DataType);
            Assert.False(legalCell.HasFormula);
            Assert.True(legalCell.Style.IncludeQuotePrefix);
        }

        [Fact]
        public async Task Endpoints_EnforceIsolation_RoleAuth_Draft409_Headers_FilenameSanitizing_AndAuditRow()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var (draftSup, admin) = await SeedFullSupplierAsync(db, OverallStatus.Draft, codeOverride: "SUP/01*BAD");
            var (submittedSup, _) = await SeedFullSupplierAsync(db, OverallStatus.FormSubmitted);

            var adminToken = jwt.GenerateAdminToken(admin).Token;
            var draftToken = jwt.GenerateSupplierToken(draftSup).Token;

            var client = _factory.CreateClient();

            // 1) No token -> 401
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/supplier/export/excel")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/admin/verifications/{submittedSup.SupplierId}/export/excel")).StatusCode);

            // 2) Supplier token on Admin endpoint -> 403
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", draftToken);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/admin/verifications/{submittedSup.SupplierId}/export/excel")).StatusCode);

            // 3) Supplier A passing Supplier B's id and includeSectionI=true in query string still gets ONLY Supplier A (1 sheet)
            var selfRes = await client.GetAsync($"/api/supplier/export/excel?supplierId={submittedSup.SupplierId}&includeSectionI=true");
            Assert.Equal(HttpStatusCode.OK, selfRes.StatusCode);
            Assert.Equal(ExcelExportDefaults.ExcelContentType, selfRes.Content.Headers.ContentType?.MediaType);
            Assert.Equal("nosniff", selfRes.Headers.GetValues("X-Content-Type-Options").First());
            Assert.Contains("no-store", selfRes.Headers.CacheControl?.ToString() ?? string.Empty);
            var cd = selfRes.Content.Headers.ContentDisposition?.FileNameStar ?? selfRes.Content.Headers.ContentDisposition?.FileName ?? string.Empty;
            Assert.Contains("SupplierKYC_SUP_01_BAD_", cd);

            using (var wb = new XLWorkbook(new MemoryStream(await selfRes.Content.ReadAsByteArrayAsync())))
            {
                Assert.Single(wb.Worksheets);
                var allText = string.Join(" ", wb.Worksheet(1).CellsUsed().Select(c => c.GetString()));
                Assert.Contains("SUP/01*BAD", allText);
                Assert.DoesNotContain(submittedSup.SupplierCode, allText);
            }

            // 4) Admin export of Draft supplier -> 409 EXPORT_NOT_AVAILABLE
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            var draftAdminRes = await client.GetAsync($"/api/admin/verifications/{draftSup.SupplierId}/export/excel");
            Assert.Equal(HttpStatusCode.Conflict, draftAdminRes.StatusCode);
            Assert.Contains("EXPORT_NOT_AVAILABLE", await draftAdminRes.Content.ReadAsStringAsync());

            // 5) Admin export of Submitted supplier -> 200 + audit row with AdminId and no values
            var okAdminRes = await client.GetAsync($"/api/admin/verifications/{submittedSup.SupplierId}/export/excel");
            Assert.Equal(HttpStatusCode.OK, okAdminRes.StatusCode);
            using var verifyScope = _factory.Services.CreateScope();
            var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var audit = await verifyDb.SupplierSubmissionHistory
                .AsNoTracking()
                .Where(h => h.SupplierId == submittedSup.SupplierId && h.Action == "ExcelExported")
                .FirstOrDefaultAsync();
            Assert.NotNull(audit);
            Assert.Equal("Admin", audit!.PerformedByRole);
            Assert.Equal(admin.AdminUserId, audit.PerformedByUserId);
            Assert.Null(audit.Remarks);
        }

        [Fact]
        public async Task ExportService_LogsOnlyIdsAndExportType_NeverLeaksSensitiveValues()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var reqSvc = scope.ServiceProvider.GetRequiredService<IDocumentRequirementService>();
            var (supplier, admin) = await SeedFullSupplierAsync(db, OverallStatus.FormSubmitted);

            var logger = new CapturingLogger<ExcelExportService>();
            var svc = new ExcelExportService(db, reqSvc, logger);

            await svc.BuildSupplierWorkbookAsync(supplier.SupplierId, ExportAudience.Supplier);
            await svc.BuildSupplierWorkbookAsync(supplier.SupplierId, ExportAudience.Admin, admin.AdminUserId);

            Assert.Equal(2, logger.Messages.Count);
            var allLogs = string.Join("\n", logger.Messages);
            Assert.Contains($"SupplierId={supplier.SupplierId}", allLogs);
            Assert.DoesNotContain("AE070331234567890123456", allLogs);
            Assert.DoesNotContain("001002345678901", allLogs);
            Assert.DoesNotContain("Al Noor Trading", allLogs);
            Assert.DoesNotContain("@alnoor.ae", allLogs);
            Assert.DoesNotContain("secret_storage", allLogs);
        }

        [Fact]
        public async Task ExportEndpoint_EnforcesConfiguredRateLimit_Returns429()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
            var (supplier, _) = await SeedFullSupplierAsync(db, OverallStatus.Draft);

            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", jwt.GenerateSupplierToken(supplier).Token);

            // Default configured ExportPermitLimit is 10 per minute per user
            for (int i = 0; i < ExcelExportDefaults.DefaultExportRateLimitPerMinute; i++)
            {
                var okRes = await client.GetAsync("/api/supplier/export/excel");
                Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
            }

            // 11th request within the same minute must return 429 TooManyRequests
            var limitedRes = await client.GetAsync("/api/supplier/export/excel");
            Assert.Equal(HttpStatusCode.TooManyRequests, limitedRes.StatusCode);
        }

        [Fact]
        public async Task BulkExport_RespectsFilters_AndRejectsExceedingMaxRows()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var svc = scope.ServiceProvider.GetRequiredService<IExcelExportService>();
            var (sup1, admin) = await SeedFullSupplierAsync(db, OverallStatus.FormSubmitted);
            await SeedFullSupplierAsync(db, OverallStatus.Approved);

            var res = await svc.BuildBulkWorkbookAsync(
                new ReviewQueueQueryDto { Search = sup1.SupplierCode },
                admin.AdminUserId);

            using (var wb = new XLWorkbook(new MemoryStream(res.Content)))
            {
                var ws = wb.Worksheet(ExcelExportDefaults.BulkSuppliersSheetName);
                Assert.Equal(2, ws.RowsUsed().Count());
                Assert.Equal(sup1.SupplierCode, ws.Cell(2, 1).GetString());
            }

            await Assert.ThrowsAsync<ExportTooLargeException>(() =>
                svc.BuildBulkWorkbookAsync(new ReviewQueueQueryDto(), admin.AdminUserId, maxRowsOverride: 1));
        }
    }
}
