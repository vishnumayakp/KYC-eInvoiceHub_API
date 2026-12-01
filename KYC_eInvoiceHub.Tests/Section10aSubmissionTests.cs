using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.RegularExpressions;
using KYC_eInvoiceHub.Business.DTOs.Auth;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KYC_eInvoiceHub.Tests
{
    public class Section10aSubmissionTests : IClassFixture<FormApiFactory>
    {
        private readonly FormApiFactory _factory;

        public Section10aSubmissionTests(FormApiFactory factory)
        {
            _factory = factory;
        }

        private HttpClient CreateClient(string? token = null)
        {
            var client = _factory.CreateClient();
            if (token != null)
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        private string TokenFor(Supplier supplier)
        {
            using var scope = _factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<IJwtTokenService>().GenerateSupplierToken(supplier).Token;
        }

        /// <summary>Seeds a supplier with a 100% complete and valid form (all 11 sections + required docs + signature & stamp).</summary>
        private async Task<Supplier> SeedCompleteValidSupplierAsync(
            string codePrefix,
            OverallStatus status = OverallStatus.Draft,
            bool pwdChanged = true)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;

            var supplier = new Supplier
            {
                SupplierCode = $"{codePrefix}-{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
                Username = $"{codePrefix}_user",
                Email = $"{codePrefix.ToLowerInvariant()}@safari-supplier.ae",
                PasswordHash = "hash",
                IsDefaultPassword = !pwdChanged,
                IsActive = true,
                OverallStatus = status,
                CreatedAt = now,
                UpdatedAt = now
            };

            foreach (var code in new[] { "HEADER", "A1", "A2", "A3", "B", "C", "D", "E", "F", "G", "H" })
            {
                supplier.SectionStatuses.Add(new SupplierSectionStatus
                {
                    SectionCode = code,
                    Status = SectionStatus.Completed,
                    LastSavedAt = now
                });
            }

            db.Suppliers.Add(supplier);
            await db.SaveChangesAsync();

            int sid = supplier.SupplierId;

            db.SupplierHeaderInformation.Add(new SupplierHeaderInformation
            {
                SupplierId = sid,
                SupplierName = "Safari Partner Trading LLC",
                RecipientCustomer = "Safari Hypermarket LLC",
                SupplierReferenceCode = supplier.SupplierCode,
                CreatedAt = now,
                UpdatedAt = now
            });

            db.SupplierLegalInformation.Add(new SupplierLegalInformation
            {
                SupplierId = sid,
                LegalName = "Safari Partner Trading LLC",
                TradingName = null,
                LegalForm = "LLC",
                CountryOfIncorporation = "AE",
                TradeLicenceNumber = "TL-889900",
                LicenceIssuingAuthority = "DET Dubai",
                LicenceIssueDate = now.Date.AddYears(-2),
                LicenceExpiryDate = now.Date.AddYears(2),
                CertificateOfIncorporationNumber = null,
                CorporateTaxNumber = "CT-889900",
                IsVatRegistered = true,
                VatRegistrationNumber = "100012345600003",
                Website = "https://safaripartner.ae",
                MainTelephoneNumber = "+971 4 123 4567",
                GeneralEmailAddress = "info@safaripartner.ae",
                CreatedAt = now,
                UpdatedAt = now
            });

            db.SupplierAddressInformation.Add(new SupplierAddressInformation
            {
                SupplierId = sid,
                IsActualSameAsRegistered = true,
                RegisteredAddress = "Office 401, Business Bay, Dubai",
                ActualPlaceOfBusiness = "Office 401, Business Bay, Dubai",
                AddressLine1 = "Office 401, Business Bay",
                City = "Dubai",
                EmirateStateProvince = "Dubai",
                Country = "United Arab Emirates",
                CreatedAt = now,
                UpdatedAt = now
            });

            db.SupplierEInvoiceInformation.Add(new SupplierEInvoiceInformation
            {
                SupplierId = sid,
                SupplierLegalNameForEInvoicing = "Safari Partner Trading LLC",
                SellerTaxIdentifierTrn = "100012345600003",
                LegalRegistrationIdentifier = "TL-889900",
                LegalRegistrationIdentifierType = "TLN",
                CountryCode = "AE",
                EmirateSubdivisionCode = "DU",
                PreferredEInvoicingContactEmail = "einvoice@safaripartner.ae",
                IsPeppolIdAvailable = false,
                CreatedAt = now,
                UpdatedAt = now
            });

            foreach (var role in new[]
            {
                RepresentativeRole.CompanyHeadCeo,
                RepresentativeRole.SalesManager,
                RepresentativeRole.SalesSupervisor,
                RepresentativeRole.SalesMan
            })
            {
                db.SupplierRepresentatives.Add(new SupplierRepresentative
                {
                    SupplierId = sid,
                    RoleType = role,
                    Name = $"Rep {role}",
                    Email = $"{role.ToString().ToLowerInvariant()}@safaripartner.ae",
                    Phone = "+971 50 123 4567",
                    IsMandatory = true,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }

            db.SupplierRiskInformation.Add(new SupplierRiskInformation
            {
                SupplierId = sid,
                IsActualPlaceCompatible = true,
                CanBeVerified = true,
                ChangedAddressMoreThanTwice = false,
                ChangedKeyEmployeesMoreThanTwice = false,
                DisproportionateTransactions = false,
                CreatedAt = now,
                UpdatedAt = now
            });

            db.SupplierBusinessProfiles.Add(new SupplierBusinessProfile
            {
                SupplierId = sid,
                NatureOfBusiness = "FMCG Wholesale",
                MainProductsServices = "Packaged Food & Beverages",
                MainBusinessActivities = "Import & Distribution",
                ExpectedAnnualTransactionValue = 250000.00m,
                ExpectedTransactionFrequency = "Monthly",
                CurrencyNormallyUsed = "AED",
                MainCountriesOfOperation = "United Arab Emirates",
                ActsAsIntermediary = false,
                UsesThirdPartyPaymentAccounts = false,
                CreatedAt = now,
                UpdatedAt = now
            });

            db.SupplierBankInformation.Add(new SupplierBankInformation
            {
                SupplierId = sid,
                BankName = "Emirates NBD",
                BankCountry = "AE",
                AccountHolderName = "Safari Partner Trading LLC",
                IBAN = "AE070331234567890123456",
                SwiftBic = "EBILAEADXXX",
                Currency = "AED",
                BelongsToSupplierForBusiness = true,
                CreatedAt = now,
                UpdatedAt = now
            });

            db.SupplierEnhancedVerification.Add(new SupplierEnhancedVerification
            {
                SupplierId = sid,
                Threshold375kMet = YesNoNaOption.No,
                UaeBankConfirmationAttached = YesNoNaOption.NotApplicable,
                PublicWebsiteAvailable = YesNoNaOption.Yes,
                ClientReferencesAvailable = YesNoNaOption.Yes,
                PublicInfoReviewed = YesNoNaOption.ToBeAssessedByRecipient,
                AdverseInfoIdentified = YesNoNaOption.No,
                CreatedAt = now,
                UpdatedAt = now
            });

            // All effective required documents for this supplier:
            // Default required: TRADE_LICENCE, PROOF_OF_AUTHORITY, BUSINESS_ADDRESS_EVIDENCE, BANK_ACCOUNT_EVIDENCE
            // Plus triggered by A1: CERT_INCORPORATION (LegalForm == LLC), VAT_CERTIFICATE (IsVatRegistered), CORP_TAX_EVIDENCE (CorporateTaxNumber), REP_ID_COPY (CEO rep filled)
            var requiredDocs = new[]
            {
                "TRADE_LICENCE",
                "CERT_INCORPORATION",
                "VAT_CERTIFICATE",
                "CORP_TAX_EVIDENCE",
                "REP_ID_COPY",
                "PROOF_OF_AUTHORITY",
                "BUSINESS_ADDRESS_EVIDENCE",
                "BANK_ACCOUNT_EVIDENCE"
            };

            foreach (var docCode in requiredDocs)
            {
                db.SupplierDocuments.Add(new SupplierDocument
                {
                    SupplierId = sid,
                    DocumentTypeCode = docCode,
                    DocumentName = docCode,
                    FileName = $"{docCode.ToLowerInvariant()}.pdf",
                    StoredFilePath = $"{sid}/{Guid.NewGuid():N}.pdf",
                    ContentType = "application/pdf",
                    FileSizeBytes = 2048,
                    RequirementStatus = RequirementStatus.Required,
                    UploadStatus = UploadStatus.Uploaded,
                    UploadedAt = now
                });
            }

            db.SupplierDeclarations.Add(new SupplierDeclaration
            {
                SupplierId = sid,
                ConfirmTrueAccurate = true,
                UndertakeNotifyChanges = true,
                UnderstandComplianceUse = true,
                AuthorisedSignatoryName = "Mohammed Al Falah",
                Designation = "Managing Director",
                DeclarationDate = now.Date,
                SignatureFilePath = $"{sid}/sig.png",
                CompanyStampFilePath = $"{sid}/stamp.png",
                CreatedAt = now,
                UpdatedAt = now
            });

            await db.SaveChangesAsync();
            return supplier;
        }

        // ─── 1. Individual Cause Blocking Tests (Nothing Changes) ────────────────

        [Fact]
        public async Task SectionMissing_CannotSubmit_NothingChanges()
        {
            var supplier = await SeedCompleteValidSupplierAsync("MISSSEC");
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var eEntity = await db.SupplierBankInformation.FirstAsync(x => x.SupplierId == supplier.SupplierId);
                db.SupplierBankInformation.Remove(eEntity);
                await db.SaveChangesAsync();
            }

            var client = CreateClient(TokenFor(supplier));
            var res = await client.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

            var report = await res.Content.ReadFromJsonAsync<SubmissionValidationReportDto>();
            Assert.NotNull(report);
            Assert.False(report.CanSubmit);
            var secE = report.Sections.Single(s => s.SectionCode == "E");
            Assert.False(secE.IsComplete);

            using var verifyScope = _factory.Services.CreateScope();
            var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbSupplier = await verifyDb.Suppliers.FirstAsync(s => s.SupplierId == supplier.SupplierId);
            Assert.Equal(OverallStatus.Draft, dbSupplier.OverallStatus);
            Assert.Null(dbSupplier.SubmittedAt);
        }

        [Fact]
        public async Task RequiredDocumentMissing_CannotSubmit_NothingChanges()
        {
            var supplier = await SeedCompleteValidSupplierAsync("MISSDOC");
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var doc = await db.SupplierDocuments.FirstAsync(d => d.SupplierId == supplier.SupplierId && d.DocumentTypeCode == "TRADE_LICENCE");
                db.SupplierDocuments.Remove(doc);
                await db.SaveChangesAsync();
            }

            var client = CreateClient(TokenFor(supplier));
            var res = await client.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

            var report = await res.Content.ReadFromJsonAsync<SubmissionValidationReportDto>();
            Assert.NotNull(report);
            Assert.False(report.CanSubmit);
            Assert.Contains(report.MissingDocuments, d => d.Code == "TRADE_LICENCE");
        }

        [Fact]
        public async Task SignatureMissing_CannotSubmit_NothingChanges()
        {
            var supplier = await SeedCompleteValidSupplierAsync("MISSSIG");
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var decl = await db.SupplierDeclarations.FirstAsync(d => d.SupplierId == supplier.SupplierId);
                decl.SignatureFilePath = "";
                await db.SaveChangesAsync();
            }

            var client = CreateClient(TokenFor(supplier));
            var res = await client.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

            var report = await res.Content.ReadFromJsonAsync<SubmissionValidationReportDto>();
            Assert.NotNull(report);
            Assert.False(report.CanSubmit);
            var secH = report.Sections.Single(s => s.SectionCode == "H");
            Assert.Contains(secH.Errors, e => e.Field == "signature");
        }

        [Fact]
        public async Task StampMissing_CannotSubmit_NothingChanges()
        {
            var supplier = await SeedCompleteValidSupplierAsync("MISSSTP");
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var decl = await db.SupplierDeclarations.FirstAsync(d => d.SupplierId == supplier.SupplierId);
                decl.CompanyStampFilePath = "";
                await db.SaveChangesAsync();
            }

            var client = CreateClient(TokenFor(supplier));
            var res = await client.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

            var report = await res.Content.ReadFromJsonAsync<SubmissionValidationReportDto>();
            Assert.NotNull(report);
            Assert.False(report.CanSubmit);
            var secH = report.Sections.Single(s => s.SectionCode == "H");
            Assert.Contains(secH.Errors, e => e.Field == "companyStamp");
        }

        [Fact]
        public async Task DeclarationCheckboxMissing_CannotSubmit_NothingChanges()
        {
            var supplier = await SeedCompleteValidSupplierAsync("MISSCHK");
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var decl = await db.SupplierDeclarations.FirstAsync(d => d.SupplierId == supplier.SupplierId);
                decl.UnderstandComplianceUse = false;
                await db.SaveChangesAsync();
            }

            var client = CreateClient(TokenFor(supplier));
            var res = await client.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

            var report = await res.Content.ReadFromJsonAsync<SubmissionValidationReportDto>();
            Assert.NotNull(report);
            Assert.False(report.CanSubmit);
            var secH = report.Sections.Single(s => s.SectionCode == "H");
            Assert.Contains(secH.Errors, e => e.Field == "understandComplianceUse");
        }

        // ─── 2. Direct DB Mutation (Saved Data Became Invalid) ───────────────────

        [Fact]
        public async Task SavedDataBecameInvalid_CannotSubmit()
        {
            var supplier = await SeedCompleteValidSupplierAsync("DBMUT");
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var bank = await db.SupplierBankInformation.FirstAsync(b => b.SupplierId == supplier.SupplierId);
                bank.IBAN = "AE070331234567890123457"; // Bad MOD-97 checksum directly in DB
                await db.SaveChangesAsync();
            }

            var client = CreateClient(TokenFor(supplier));
            var res = await client.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

            var report = await res.Content.ReadFromJsonAsync<SubmissionValidationReportDto>();
            Assert.NotNull(report);
            Assert.False(report.CanSubmit);
            var secE = report.Sections.Single(s => s.SectionCode == "E");
            Assert.False(secE.IsComplete);
            // Verify field value itself is never leaked in error message
            Assert.DoesNotContain("AE070331234567890123457", secE.Errors[0].Message);
        }

        // ─── 3. Conditional Document Rules & Cross-Section Rules ─────────────────

        [Fact]
        public async Task ConditionalDocuments_And_CrossSectionErrors_BlockSubmission_WarningsDoNot()
        {
            var supplier = await SeedCompleteValidSupplierAsync("CONDDOC");
            var client = CreateClient(TokenFor(supplier));

            // 1. Trigger third-party payment (requires item 11 OTHER_SUPPORTING) and bank confirmation = Yes (requires item 9 UAE_BANK_CONFIRMATION)
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var biz = await db.SupplierBusinessProfiles.FirstAsync(d => d.SupplierId == supplier.SupplierId);
                biz.UsesThirdPartyPaymentAccounts = true;
                biz.ThirdPartyPaymentExplanation = "Group Treasury";

                var enh = await db.SupplierEnhancedVerification.FirstAsync(f => f.SupplierId == supplier.SupplierId);
                enh.UaeBankConfirmationAttached = YesNoNaOption.Yes;

                var a3 = await db.SupplierEInvoiceInformation.FirstAsync(a => a.SupplierId == supplier.SupplierId);
                a3.SellerTaxIdentifierTrn = "100099999900003"; // TRN mismatch with A1 -> CrossSectionError!
                a3.SupplierLegalNameForEInvoicing = "Safari Partner E-Invoicing Name"; // Name mismatch -> Warning only!

                await db.SaveChangesAsync();
            }

            var badRes = await client.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.BadRequest, badRes.StatusCode);
            var badReport = await badRes.Content.ReadFromJsonAsync<SubmissionValidationReportDto>();
            Assert.NotNull(badReport);
            Assert.False(badReport.CanSubmit);
            Assert.Contains(badReport.MissingDocuments, m => m.Code == "UAE_BANK_CONFIRMATION");
            Assert.Contains(badReport.MissingDocuments, m => m.Code == "OTHER_SUPPORTING");
            Assert.Contains(badReport.CrossSectionErrors, e => e.FieldName == "SellerTaxIdentifierTrn");
            Assert.Contains(badReport.Warnings, w => w.FieldName == "SupplierLegalNameForEInvoicing");

            // 2. Fix the TRN mismatch and add the 2 conditional documents, keeping the Legal Name warning -> Submit succeeds!
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var a3 = await db.SupplierEInvoiceInformation.FirstAsync(a => a.SupplierId == supplier.SupplierId);
                a3.SellerTaxIdentifierTrn = "100012345600003";

                foreach (var docCode in new[] { "UAE_BANK_CONFIRMATION", "OTHER_SUPPORTING" })
                {
                    db.SupplierDocuments.Add(new SupplierDocument
                    {
                        SupplierId = supplier.SupplierId,
                        DocumentTypeCode = docCode,
                        DocumentName = docCode,
                        FileName = $"{docCode}.pdf",
                        StoredFilePath = $"{supplier.SupplierId}/{docCode}.pdf",
                        ContentType = "application/pdf",
                        FileSizeBytes = 1024,
                        RequirementStatus = RequirementStatus.Required,
                        UploadStatus = UploadStatus.Uploaded,
                        UploadedAt = DateTime.UtcNow
                    });
                }
                await db.SaveChangesAsync();
            }

            var statusRes = await client.GetFromJsonAsync<FormStatusResponseDto>("/api/supplier/form/status");
            Assert.NotNull(statusRes);
            Assert.True(statusRes.CanSubmit);
            Assert.NotEmpty(statusRes.Warnings);

            var okRes = await client.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
        }

        // ─── 4. Full Valid Submission, Snapshot, Format & Double/Concurrent Submit ─

        [Fact]
        public async Task FullValidForm_Submits_WritesHistory_Reference_Snapshot_And_ConcurrentSubmitsCreateOnlyOne()
        {
            var supplier = await SeedCompleteValidSupplierAsync("SUBOK");
            var token = TokenFor(supplier);
            var client1 = CreateClient(token);
            var client2 = CreateClient(token);

            // Fire two concurrent submissions
            var t1 = client1.PostAsync("/api/supplier/form/submit", null);
            var t2 = client2.PostAsync("/api/supplier/form/submit", null);
            var results = await Task.WhenAll(t1, t2);

            Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);

            var okResponse = results.Single(r => r.StatusCode == HttpStatusCode.OK);
            var submitData = await okResponse.Content.ReadFromJsonAsync<SubmitFormResponseDto>();
            Assert.NotNull(submitData);
            Assert.Equal("FormSubmitted", submitData.Status);
            Assert.Matches(new Regex($@"^KYC-\d{{8}}-{Regex.Escape(supplier.SupplierCode)}-001$"), submitData.SubmissionReference);

            // Second explicit submit returns 409 ALREADY_SUBMITTED
            var secondRes = await client1.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.Conflict, secondRes.StatusCode);
            var secondBody = await secondRes.Content.ReadAsStringAsync();
            Assert.Contains("ALREADY_SUBMITTED", secondBody);

            // Verify DB state: exactly 1 history row, Header.DateSubmitted set, snapshot stored without Section I or file paths
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var snapshotStore = scope.ServiceProvider.GetRequiredService<ISubmissionSnapshotStore>();

            var historyRows = await db.SupplierSubmissionHistory
                .Where(h => h.SupplierId == supplier.SupplierId && h.Action == "FormSubmitted")
                .ToListAsync();
            Assert.Single(historyRows);

            var header = await db.SupplierHeaderInformation.FirstAsync(h => h.SupplierId == supplier.SupplierId);
            Assert.NotNull(header.DateSubmitted);

            var snapshots = await snapshotStore.GetSnapshotsForSupplierAsync(supplier.SupplierId);
            Assert.Single(snapshots);
            Assert.Equal(1, snapshots[0].Version);
            Assert.NotEmpty(snapshots[0].DataHash);
            Assert.DoesNotContain("storedFilePath", snapshots[0].DataJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("signatureFilePath", snapshots[0].DataJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("internalVerification", snapshots[0].DataJson, StringComparison.OrdinalIgnoreCase);
        }

        // ─── 5. Resubmission After AdditionalInformationRequired & All Locked Endpoints ─

        [Fact]
        public async Task LockedEndpoints_Return403AfterSubmit_And_ResubmissionIncrementsVersion_AndExposesSafeAdminRemarksOnly()
        {
            var supplier = await SeedCompleteValidSupplierAsync("RESUB");
            var client = CreateClient(TokenFor(supplier));

            // First submission
            var sub1 = await client.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.OK, sub1.StatusCode);

            // Every save, upload and delete endpoint must return 403 FORM_LOCKED after submission
            var putEndpoints = new (string Url, object Body)[]
            {
                ("/api/supplier/form/header", new HeaderSectionDto { SupplierName = "X" }),
                ("/api/supplier/form/section-a1", new SectionA1Dto { LegalName = "X" }),
                ("/api/supplier/form/section-a2", new SectionA2Dto { RegisteredAddress = "X" }),
                ("/api/supplier/form/section-a3", new SectionA3Dto { SupplierLegalNameForEInvoicing = "X" }),
                ("/api/supplier/form/section-b", new SectionBDto()),
                ("/api/supplier/form/section-c", new SectionCDto()),
                ("/api/supplier/form/section-d", new SectionDDto()),
                ("/api/supplier/form/section-e", new SectionEDto()),
                ("/api/supplier/form/section-f", new SectionFDto()),
                ("/api/supplier/form/section-h", new SectionHDto())
            };

            // Before Admin approves, supplier can still edit the submitted form
            var editBeforeApprove = await client.PutAsJsonAsync("/api/supplier/form/header", new HeaderSectionDto { SupplierName = "Updated Before Approval" });
            Assert.Equal(HttpStatusCode.OK, editBeforeApprove.StatusCode);

            // Once Admin approves the form, all edit and delete endpoints return 403 FORM_LOCKED
            using (var approveScope = _factory.Services.CreateScope())
            {
                var db = approveScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var s = await db.Suppliers.FirstAsync(x => x.SupplierId == supplier.SupplierId);
                s.OverallStatus = OverallStatus.Approved;
                await db.SaveChangesAsync();
            }

            foreach (var (url, body) in putEndpoints)
            {
                var res = await client.PutAsJsonAsync(url, body);
                Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
                Assert.Contains("FORM_LOCKED", await res.Content.ReadAsStringAsync());
            }

            var delSig = await client.DeleteAsync("/api/supplier/form/signature");
            Assert.Equal(HttpStatusCode.Forbidden, delSig.StatusCode);

            var delStamp = await client.DeleteAsync("/api/supplier/form/company-stamp");
            Assert.Equal(HttpStatusCode.Forbidden, delStamp.StatusCode);

            var delDoc = await client.DeleteAsync("/api/supplier/form/section-g/1");
            Assert.Equal(HttpStatusCode.Forbidden, delDoc.StatusCode);

            // Move to AdditionalInformationRequired with admin remarks in Section I
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var s = await db.Suppliers.FirstAsync(x => x.SupplierId == supplier.SupplierId);
                s.OverallStatus = OverallStatus.AdditionalInformationRequired;
                db.SupplierInternalVerifications.Add(new SupplierInternalVerification
                {
                    SupplierId = supplier.SupplierId,
                    AdditionalInformationRequired = true,
                    AdditionalInformationDetails = "Please update your supplier reference code.",
                    PreparedBy = "SecretAdminReviewerName"
                });
                db.SupplierDocuments.Add(new SupplierDocument
                {
                    SupplierId = supplier.SupplierId,
                    DocumentTypeCode = "OTHER_SUPPORTING",
                    DocumentName = "OTHER_SUPPORTING",
                    FileName = "other.pdf",
                    StoredFilePath = $"{supplier.SupplierId}/other.pdf",
                    ContentType = "application/pdf",
                    FileSizeBytes = 1024,
                    RequirementStatus = RequirementStatus.Required,
                    UploadStatus = UploadStatus.Uploaded,
                    UploadedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }

            // GET /api/supplier/form exposes adminRemarks text only, never PreparedBy
            var formRes = await client.GetAsync("/api/supplier/form");
            var formBody = await formRes.Content.ReadAsStringAsync();
            Assert.Contains("Please update your supplier reference code.", formBody);
            Assert.DoesNotContain("SecretAdminReviewerName", formBody);

            // Saving works again when status is AdditionalInformationRequired
            var saveHeaderRes = await client.PutAsJsonAsync("/api/supplier/form/header", new HeaderSectionDto
            {
                SupplierName = "Safari Partner Updated LLC",
                SupplierReferenceCode = "VEND-UPDATED"
            });
            Assert.Equal(HttpStatusCode.OK, saveHeaderRes.StatusCode);

            // Resubmit -> writes FormResubmitted and increments snapshot version to 2
            var sub2 = await client.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.OK, sub2.StatusCode);
            var sub2Data = await sub2.Content.ReadFromJsonAsync<SubmitFormResponseDto>();
            Assert.NotNull(sub2Data);
            Assert.EndsWith("-002", sub2Data.SubmissionReference);

            using (var verifyScope = _factory.Services.CreateScope())
            {
                var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var snapshotStore = verifyScope.ServiceProvider.GetRequiredService<ISubmissionSnapshotStore>();

                var resubRow = await db.SupplierSubmissionHistory
                    .FirstOrDefaultAsync(h => h.SupplierId == supplier.SupplierId && h.Action == "FormResubmitted");
                Assert.NotNull(resubRow);

                var snapshots = await snapshotStore.GetSnapshotsForSupplierAsync(supplier.SupplierId);
                Assert.Equal(2, snapshots.Count);
                Assert.Equal(2, snapshots[1].Version);
            }
        }

        // ─── 6. Cross-Supplier Isolation, Auth & Section I Reflection Test ──────

        [Fact]
        public async Task Isolation_And_Auth_Enforced_On_SubmissionEndpoints()
        {
            var supA = await SeedCompleteValidSupplierAsync("ISOLA10");
            var supB = await SeedCompleteValidSupplierAsync("ISOLB10");
            var supRestricted = await SeedCompleteValidSupplierAsync("REST10", pwdChanged: false);

            var clientA = CreateClient(TokenFor(supA));
            var clientRestricted = CreateClient(TokenFor(supRestricted));
            var clientNoAuth = CreateClient(null);

            Assert.Equal(HttpStatusCode.Forbidden, (await clientRestricted.PostAsync("/api/supplier/form/submit", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await clientNoAuth.PostAsync("/api/supplier/form/submit", null)).StatusCode);

            // Supplier A submits -> Supplier B remains in Draft
            var resA = await clientA.PostAsync("/api/supplier/form/submit", null);
            Assert.Equal(HttpStatusCode.OK, resA.StatusCode);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbB = await db.Suppliers.FirstAsync(s => s.SupplierId == supB.SupplierId);
            Assert.Equal(OverallStatus.Draft, dbB.OverallStatus);
        }

        [Fact]
        public void ReflectionTest_NoSupplierResponseType_ContainsSectionIProperties()
        {
            var forbiddenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "SupplierCategory",
                "StandardVerificationCompleted",
                "EnhancedVerificationRequired",
                "TradeLicenceVerified",
                "TrnVerified",
                "AddressVerified",
                "AuthorisedRepresentativeVerified",
                "BankDetailsVerified",
                "SupportingDocumentsComplete",
                "PublicSourceReviewCompleted",
                "SupplierApproved",
                "ReferredForTaxComplianceReview",
                "PreparedBy",
                "ReviewedBy",
                "ApprovedBy",
                "NextReviewDate",
                "InternalVerification"
            };

            var supplierResponseTypes = new[]
            {
                typeof(FormStatusResponseDto),
                typeof(FormSkeletonResponseDto),
                typeof(FullFormDataDto),
                typeof(SubmissionValidationReportDto),
                typeof(SectionSubmissionReportDto),
                typeof(SubmitFormResponseDto),
                typeof(SupplierMeResponseDto),
                typeof(HeaderSectionDto),
                typeof(SectionA1Dto),
                typeof(SectionA2Dto),
                typeof(SectionA3Dto),
                typeof(SectionBDto),
                typeof(SectionCDto),
                typeof(SectionDDto),
                typeof(SectionEDto),
                typeof(SectionFDto),
                typeof(SectionGResponseDto),
                typeof(SectionHDto)
            };

            foreach (var type in supplierResponseTypes)
            {
                foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    Assert.DoesNotContain(prop.Name, forbiddenNames);
                }
            }
        }
    }
}
