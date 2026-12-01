using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.DTOs.Auth;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.Business.Services.Admin;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KYC_eInvoiceHub.Tests
{
    public class Section11aAdminVerificationTests : IClassFixture<FormApiFactory>
    {
        private readonly FormApiFactory _factory;

        public Section11aAdminVerificationTests(FormApiFactory factory)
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

        private async Task<(AdminUser Admin, string Token)> SeedAdminAsync(string username)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var admin = new AdminUser
            {
                Username = $"{username}_{Guid.NewGuid():N}"[..16],
                Email = $"{username}_{Guid.NewGuid():N}"[..10] + "@safari.ae",
                PasswordHash = "hash",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            db.AdminUsers.Add(admin);
            await db.SaveChangesAsync();

            var token = jwt.GenerateAdminToken(admin).Token;
            return (admin, token);
        }

        private async Task<(Supplier Supplier, string Token)> SeedSupplierAsync(
            string codePrefix,
            OverallStatus status,
            DateTime? submittedAt = null,
            bool isActive = true,
            DateTime? lastLoginAt = null)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
            var now = DateTime.UtcNow;

            var s = new Supplier
            {
                SupplierCode = $"{codePrefix}-{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
                Username = $"{codePrefix}_user",
                Email = $"{codePrefix.ToLowerInvariant()}@vendor.ae",
                PasswordHash = "hash",
                IsDefaultPassword = false,
                IsActive = isActive,
                OverallStatus = status,
                SubmittedAt = submittedAt,
                LastLoginAt = lastLoginAt,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Suppliers.Add(s);
            await db.SaveChangesAsync();

            db.SupplierHeaderInformation.Add(new SupplierHeaderInformation
            {
                SupplierId = s.SupplierId,
                SupplierName = $"{codePrefix} Trading LLC",
                RecipientCustomer = "Safari Hypermarket LLC",
                DateSubmitted = submittedAt,
                CreatedAt = now,
                UpdatedAt = now
            });
            await db.SaveChangesAsync();

            return (s, jwt.GenerateSupplierToken(s).Token);
        }

        // ─── 1. Status Machine Unit Tests ────────────────────────────────────────

        [Theory]
        [InlineData(OverallStatus.Draft, OverallStatus.FormSubmitted, true)]
        [InlineData(OverallStatus.FormCompleted, OverallStatus.FormSubmitted, true)]
        [InlineData(OverallStatus.FormSubmitted, OverallStatus.UnderAdminReview, true)]
        [InlineData(OverallStatus.UnderAdminReview, OverallStatus.AdditionalInformationRequired, true)]
        [InlineData(OverallStatus.UnderAdminReview, OverallStatus.Approved, true)]
        [InlineData(OverallStatus.UnderAdminReview, OverallStatus.Rejected, true)]
        [InlineData(OverallStatus.AdditionalInformationRequired, OverallStatus.FormSubmitted, true)]
        [InlineData(OverallStatus.Draft, OverallStatus.Approved, false)]
        [InlineData(OverallStatus.FormSubmitted, OverallStatus.Approved, false)]
        [InlineData(OverallStatus.FormSubmitted, OverallStatus.Rejected, false)]
        [InlineData(OverallStatus.FormSubmitted, OverallStatus.AdditionalInformationRequired, false)]
        [InlineData(OverallStatus.Approved, OverallStatus.UnderAdminReview, false)]
        [InlineData(OverallStatus.Approved, OverallStatus.Rejected, false)]
        [InlineData(OverallStatus.Approved, OverallStatus.AdditionalInformationRequired, false)]
        [InlineData(OverallStatus.Rejected, OverallStatus.UnderAdminReview, false)]
        [InlineData(OverallStatus.Rejected, OverallStatus.Approved, false)]
        [InlineData(OverallStatus.Rejected, OverallStatus.FormSubmitted, false)]
        public void StatusMachine_ValidAndInvalidTransitions_Enforced(OverallStatus from, OverallStatus to, bool expectedAllowed)
        {
            Assert.Equal(expectedAllowed, VerificationStatusMachine.CanTransition(from, to));

            if (expectedAllowed)
            {
                VerificationStatusMachine.EnsureTransition(from, to);
            }
            else
            {
                Assert.Throws<InvalidStatusTransitionException>(() => VerificationStatusMachine.EnsureTransition(from, to));
            }
        }

        // ─── 2. RiskFlagService Unit Tests (All Flags + Threshold Boundaries) ────

        [Fact]
        public void RiskFlagService_EvaluatesAllFlags_AndThresholdBoundaries()
        {
            var today = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

            // Clean supplier -> 0 flags
            var cleanFlags = RiskFlagService.Evaluate(
                a1: new SupplierLegalInformation
                {
                    CountryOfIncorporation = "United Arab Emirates",
                    LicenceExpiryDate = today.AddDays(120),
                    VatRegistrationNumber = "100012345600003"
                },
                a3: new SupplierEInvoiceInformation { SellerTaxIdentifierTrn = "100012345600003" },
                c: new SupplierRiskInformation { IsActualPlaceCompatible = true, CanBeVerified = true },
                d: new SupplierBusinessProfile { ExpectedAnnualTransactionValue = 374_999.99m },
                e: new SupplierBankInformation { BankCountry = "AE" },
                f: new SupplierEnhancedVerification { UaeBankConfirmationAttached = YesNoNaOption.NotApplicable, AdverseInfoIdentified = YesNoNaOption.No },
                documents: new List<SupplierDocument> { new() { DocumentTypeCode = "TRADE_LICENCE", UploadStatus = UploadStatus.Uploaded } },
                documentRequirements: new Dictionary<string, bool> { ["TRADE_LICENCE"] = true },
                resubmissionCount: 2,
                utcNow: today);
            Assert.Empty(cleanFlags);

            // Expiring soon boundary (exactly 60 days -> Medium)
            var expiringSoonFlags = RiskFlagService.Evaluate(
                a1: new SupplierLegalInformation { CountryOfIncorporation = "AE", LicenceExpiryDate = today.AddDays(60) },
                a3: null, c: null, d: null, e: null, f: null,
                documents: Array.Empty<SupplierDocument>(),
                documentRequirements: new Dictionary<string, bool>(),
                resubmissionCount: 0,
                utcNow: today);
            Assert.Contains(expiringSoonFlags, f => f.Code == "LICENCE_EXPIRING_SOON" && f.Severity == "Medium");

            // All risk flags triggered simultaneously
            var allFlags = RiskFlagService.Evaluate(
                a1: new SupplierLegalInformation
                {
                    CountryOfIncorporation = "AE",
                    LicenceExpiryDate = today.AddDays(-1), // Expired -> High
                    VatRegistrationNumber = "100012345600003"
                },
                a3: new SupplierEInvoiceInformation { SellerTaxIdentifierTrn = "100099999900003" }, // TRN mismatch -> High
                c: new SupplierRiskInformation
                {
                    IsActualPlaceCompatible = false, // Medium
                    CanBeVerified = true,
                    ChangedAddressMoreThanTwice = true // High
                },
                d: new SupplierBusinessProfile
                {
                    UsesThirdPartyPaymentAccounts = true, // Medium
                    ActsAsIntermediary = true, // Low
                    ExpectedAnnualTransactionValue = 375_000m // Exact threshold -> Low
                },
                e: new SupplierBankInformation { BankCountry = "GB" }, // Differs from AE -> Low
                f: new SupplierEnhancedVerification
                {
                    UaeBankConfirmationAttached = YesNoNaOption.No, // Missing/No above threshold -> Medium
                    AdverseInfoIdentified = YesNoNaOption.Yes // High
                },
                documents: new List<SupplierDocument>
                {
                    new() { DocumentTypeCode = "TRADE_LICENCE", UploadStatus = UploadStatus.Rejected } // Rejected -> Medium
                },
                documentRequirements: new Dictionary<string, bool> { ["TRADE_LICENCE"] = true, ["BANK_ACCOUNT_EVIDENCE"] = true },
                resubmissionCount: 3, // > 2 -> Low
                utcNow: today);

            Assert.Contains(allFlags, f => f.Code == "RISK_INDICATOR_TRIGGERED" && f.Severity == "High");
            Assert.Contains(allFlags, f => f.Code == "PREMISES_VERIFICATION_CONCERN" && f.Severity == "Medium");
            Assert.Contains(allFlags, f => f.Code == "TRN_MISMATCH" && f.Severity == "High");
            Assert.Contains(allFlags, f => f.Code == "LICENCE_EXPIRED" && f.Severity == "High");
            Assert.Contains(allFlags, f => f.Code == "THIRD_PARTY_PAYMENT" && f.Severity == "Medium");
            Assert.Contains(allFlags, f => f.Code == "ACTS_AS_INTERMEDIARY" && f.Severity == "Low");
            Assert.Contains(allFlags, f => f.Code == "ENHANCED_THRESHOLD_MET" && f.Severity == "Low");
            Assert.Contains(allFlags, f => f.Code == "BANK_CONFIRMATION_MISSING_ABOVE_THRESHOLD" && f.Severity == "Medium");
            Assert.Contains(allFlags, f => f.Code == "ADVERSE_INFO_IDENTIFIED" && f.Severity == "High");
            Assert.Contains(allFlags, f => f.Code == "CROSS_BORDER_BANK" && f.Severity == "Low");
            Assert.Contains(allFlags, f => f.Code == "DOCUMENT_ISSUES" && f.Severity == "Medium");
            Assert.Contains(allFlags, f => f.Code == "MULTIPLE_RESUBMISSIONS" && f.Severity == "Low");
            Assert.Equal(8, RiskFlagService.CountHighAndMedium(allFlags)); // 4 High + 4 Medium
        }

        // ─── 3. Dashboard Stats & Submitted Queue (Paging, Search, Filter, Sort) ─

        [Fact]
        public async Task DashboardStats_And_SubmittedQueue_WorkCorrectly()
        {
            var (_, adminToken) = await SeedAdminAsync("stats_admin");
            var client = CreateClient(adminToken);

            var before = await client.GetFromJsonAsync<AdminDashboardStatsDto>("/api/admin/verifications/dashboard-stats");
            Assert.NotNull(before);

            var olderTime = DateTime.UtcNow.AddDays(-5);
            var newerTime = DateTime.UtcNow.AddDays(-1);

            var (sPendingOld, _) = await SeedSupplierAsync("QOLD", OverallStatus.FormSubmitted, submittedAt: olderTime, lastLoginAt: DateTime.UtcNow);
            var (sPendingNew, _) = await SeedSupplierAsync("QNEW", OverallStatus.FormSubmitted, submittedAt: newerTime, lastLoginAt: DateTime.UtcNow);
            var (sUnderReview, _) = await SeedSupplierAsync("QREV", OverallStatus.UnderAdminReview, submittedAt: DateTime.UtcNow.AddDays(-2), lastLoginAt: DateTime.UtcNow);
            await SeedSupplierAsync("QAPP", OverallStatus.Approved, submittedAt: DateTime.UtcNow.AddDays(-3), lastLoginAt: DateTime.UtcNow);
            await SeedSupplierAsync("QREJ", OverallStatus.Rejected, submittedAt: DateTime.UtcNow.AddDays(-3), isActive: false, lastLoginAt: null);

            var after = await client.GetFromJsonAsync<AdminDashboardStatsDto>("/api/admin/verifications/dashboard-stats");
            Assert.NotNull(after);
            Assert.Equal(before.Total + 5, after.Total);
            Assert.Equal(before.Active + 4, after.Active);
            Assert.Equal(before.PendingSubmissions + 2, after.PendingSubmissions);
            Assert.Equal(before.UnderReview + 1, after.UnderReview);
            Assert.Equal(before.Approved + 1, after.Approved);
            Assert.Equal(before.Rejected + 1, after.Rejected);
            Assert.Equal(before.NeverLoggedIn + 1, after.NeverLoggedIn);
            Assert.True(after.OldestPendingDays >= 5);

            // Queue default order: oldest FormSubmitted first
            var queue = await client.GetFromJsonAsync<PagedReviewQueueResponseDto>(
                "/api/admin/verifications/submitted?status=FormSubmitted&page=1&pageSize=10");
            Assert.NotNull(queue);
            var idxOld = queue.Items.FindIndex(i => i.SupplierId == sPendingOld.SupplierId);
            var idxNew = queue.Items.FindIndex(i => i.SupplierId == sPendingNew.SupplierId);
            Assert.True(idxOld >= 0 && idxNew > idxOld);
            Assert.True(queue.Items[idxOld].DaysWaiting >= 5);

            // Search filter by supplier code
            var searched = await client.GetFromJsonAsync<PagedReviewQueueResponseDto>(
                $"/api/admin/verifications/submitted?search={sUnderReview.SupplierCode}");
            Assert.NotNull(searched);
            Assert.Single(searched.Items);
            Assert.Equal(sUnderReview.SupplierId, searched.Items[0].SupplierId);
        }

        // ─── 4. Dossier Opening, Section I Validation, Concurrency & No Status Change ─

        [Fact]
        public async Task FullDossier_MovesToUnderReviewOnce_And_SectionI_ValidatesAndEnforcesOptimisticConcurrency()
        {
            var (admin1, token1) = await SeedAdminAsync("admin_one");
            var (admin2, token2) = await SeedAdminAsync("admin_two");
            var client1 = CreateClient(token1);
            var client2 = CreateClient(token2);

            var (supplier, _) = await SeedSupplierAsync("DOSS", OverallStatus.FormSubmitted, submittedAt: DateTime.UtcNow);

            // First open moves FormSubmitted -> UnderAdminReview and writes 1 ReviewStarted history row
            var d1 = await client1.GetFromJsonAsync<FullDossierResponseDto>($"/api/admin/verifications/{supplier.SupplierId}/full-dossier");
            Assert.NotNull(d1);
            Assert.Equal("UnderAdminReview", d1.Status);
            Assert.True(d1.StatusTransitionedToUnderReview);

            // Second open does NOT add another ReviewStarted history row
            var d2 = await client2.GetFromJsonAsync<FullDossierResponseDto>($"/api/admin/verifications/{supplier.SupplierId}/full-dossier");
            Assert.NotNull(d2);
            Assert.Equal("UnderAdminReview", d2.Status);
            Assert.False(d2.StatusTransitionedToUnderReview);

            var historyAfterOpens = await client1.GetFromJsonAsync<List<AuditHistoryItemDto>>($"/api/admin/verifications/{supplier.SupplierId}/history");
            Assert.NotNull(historyAfterOpens);
            Assert.Single(historyAfterOpens, h => h.Action == "ReviewStarted");
            Assert.Equal(admin1.AdminUserId, historyAfterOpens.Single(h => h.Action == "ReviewStarted").PerformedByUserId);

            // Section I validation errors: AdditionalInfoRequired without details, SupplierApproved without ApprovedBy, NextReviewDate <= Date
            var badSecI = new SectionIDto
            {
                AdditionalInformationRequired = true,
                AdditionalInformationDetails = "",
                SupplierApproved = true,
                ApprovedBy = "",
                Date = DateTime.UtcNow.Date,
                NextReviewDate = DateTime.UtcNow.Date,
                Version = d1.SectionI.Version
            };
            var badRes = await client1.PutAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/section-i", badSecI);
            Assert.Equal(HttpStatusCode.BadRequest, badRes.StatusCode);

            // Valid Section I save by Admin 1 (does NOT change supplier status)
            var validSecI = new SectionIDto
            {
                SupplierCategory = "Strategic",
                StandardVerificationCompleted = true,
                TradeLicenceVerified = true,
                TrnVerified = "Yes",
                AddressVerified = true,
                AuthorisedRepresentativeVerified = true,
                BankDetailsVerified = true,
                SupportingDocumentsComplete = true,
                PublicSourceReviewCompleted = "NA",
                PreparedBy = admin1.Username,
                ReviewedBy = admin1.Username,
                ApprovedBy = "Finance Director",
                Date = DateTime.UtcNow.Date,
                NextReviewDate = DateTime.UtcNow.Date.AddYears(1),
                Version = d1.SectionI.Version
            };
            var save1 = await client1.PutAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/section-i", validSecI);
            Assert.Equal(HttpStatusCode.OK, save1.StatusCode);
            var savedSecI = await save1.Content.ReadFromJsonAsync<SectionIDto>();
            Assert.NotNull(savedSecI);
            Assert.NotEqual(d1.SectionI.Version, savedSecI.Version);

            // Verify status remained UnderAdminReview
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var sDb = await db.Suppliers.FirstAsync(s => s.SupplierId == supplier.SupplierId);
                Assert.Equal(OverallStatus.UnderAdminReview, sDb.OverallStatus);
            }

            // Admin 2 attempts to save using stale version from d2 -> 409 SECTION_CHANGED
            var staleSecI = new SectionIDto
            {
                SupplierCategory = "High-Risk",
                Version = d2.SectionI.Version
            };
            var staleRes = await client2.PutAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/section-i", staleSecI);
            Assert.Equal(HttpStatusCode.Conflict, staleRes.StatusCode);
            Assert.Contains("SECTION_CHANGED", await staleRes.Content.ReadAsStringAsync());
        }

        // ─── 5. Request-Info Unlocks Supplier Form & Exposes Safe Remarks Only ───

        [Fact]
        public async Task RequestInfo_UnlocksSupplierForm_AndExposesRemarksOnly()
        {
            var (admin, adminToken) = await SeedAdminAsync("req_admin");
            var (supplier, supplierToken) = await SeedSupplierAsync("REQI", OverallStatus.UnderAdminReview, submittedAt: DateTime.UtcNow);
            var adminClient = CreateClient(adminToken);
            var supClient = CreateClient(supplierToken);

            // Too short -> 400
            var shortRes = await adminClient.PostAsJsonAsync(
                $"/api/admin/verifications/{supplier.SupplierId}/request-info",
                new RequestInfoBodyDto { Details = "short" });
            Assert.Equal(HttpStatusCode.BadRequest, shortRes.StatusCode);

            // Valid request-info
            var okRes = await adminClient.PostAsJsonAsync(
                $"/api/admin/verifications/{supplier.SupplierId}/request-info",
                new RequestInfoBodyDto { Details = "Please upload an updated trade licence showing the renewed expiry date." });
            Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);

            // Supplier can now save header again (unlocked)
            var saveRes = await supClient.PutAsJsonAsync("/api/supplier/form/header", new HeaderSectionDto
            {
                SupplierName = "Updated After Request Info LLC"
            });
            Assert.Equal(HttpStatusCode.OK, saveRes.StatusCode);

            // Supplier GET /api/supplier/form sees ONLY adminRemarks text
            var formBody = await (await supClient.GetAsync("/api/supplier/form")).Content.ReadAsStringAsync();
            Assert.Contains("Please upload an updated trade licence showing the renewed expiry date.", formBody);
            Assert.DoesNotContain(admin.Username, formBody);
        }

        // ─── 6. Approve Prerequisites & Review Closed ────────────────────────────

        [Fact]
        public async Task Approve_EnforcesPrerequisites_SetsApproved_AndClosesSectionI()
        {
            var (admin, adminToken) = await SeedAdminAsync("app_admin");
            var (supplier, _) = await SeedSupplierAsync("APPR", OverallStatus.UnderAdminReview, submittedAt: DateTime.UtcNow);
            var client = CreateClient(adminToken);

            // Approve without prerequisites -> 400 PREREQUISITES_NOT_MET listing unmet items
            var blockedRes = await client.PostAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/approve", new ApproveSupplierBodyDto());
            Assert.Equal(HttpStatusCode.BadRequest, blockedRes.StatusCode);
            var blockedBody = await blockedRes.Content.ReadAsStringAsync();
            Assert.Contains("PREREQUISITES_NOT_MET", blockedBody);
            Assert.Contains("StandardVerificationCompleted", blockedBody);
            Assert.Contains("TradeLicenceVerified", blockedBody);
            Assert.Contains("BankDetailsVerified", blockedBody);
            Assert.Contains("ApprovedBy", blockedBody);
            Assert.Contains("NextReviewDate", blockedBody);

            // Save Section I with all prerequisites met
            var secIRes = await client.PutAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/section-i", new SectionIDto
            {
                StandardVerificationCompleted = true,
                TradeLicenceVerified = true,
                BankDetailsVerified = true,
                ApprovedBy = "CFO Safari",
                Date = DateTime.UtcNow.Date,
                NextReviewDate = DateTime.UtcNow.Date.AddYears(1),
                Version = "0"
            });
            Assert.Equal(HttpStatusCode.OK, secIRes.StatusCode);
            var savedSecI = await secIRes.Content.ReadFromJsonAsync<SectionIDto>();

            // Approve succeeds
            var okApprove = await client.PostAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/approve", new ApproveSupplierBodyDto());
            Assert.Equal(HttpStatusCode.OK, okApprove.StatusCode);

            // Section I is now read-only -> 403 REVIEW_CLOSED
            var closedRes = await client.PutAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/section-i", new SectionIDto
            {
                SupplierCategory = "Changed",
                Version = savedSecI!.Version
            });
            Assert.Equal(HttpStatusCode.Forbidden, closedRes.StatusCode);
            Assert.Contains("REVIEW_CLOSED", await closedRes.Content.ReadAsStringAsync());

            // Approved is terminal -> trying to reject returns 409 INVALID_TRANSITION
            var termRes = await client.PostAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/reject", new RejectSupplierBodyDto
            {
                Reason = "Attempting to reject an already approved supplier."
            });
            Assert.Equal(HttpStatusCode.Conflict, termRes.StatusCode);
            Assert.Contains("INVALID_TRANSITION", await termRes.Content.ReadAsStringAsync());
        }

        // ─── 7. Reject Locks Permanently & Document Review ───────────────────────

        [Fact]
        public async Task Reject_LocksPermanently_And_DocumentReview_UpdatesStatusWithoutFileNameInHistory()
        {
            var (admin, adminToken) = await SeedAdminAsync("rej_admin");
            var (supplier, supToken) = await SeedSupplierAsync("REJT", OverallStatus.UnderAdminReview, submittedAt: DateTime.UtcNow);
            var adminClient = CreateClient(adminToken);
            var supClient = CreateClient(supToken);

            // Seed a document for review
            int docId;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var doc = new SupplierDocument
                {
                    SupplierId = supplier.SupplierId,
                    DocumentTypeCode = "TRADE_LICENCE",
                    DocumentName = "Valid Trade Licence",
                    FileName = "secret_trade_licence_2026.pdf",
                    StoredFilePath = $"{supplier.SupplierId}/guid.pdf",
                    ContentType = "application/pdf",
                    FileSizeBytes = 1024,
                    RequirementStatus = RequirementStatus.Required,
                    UploadStatus = UploadStatus.Uploaded,
                    UploadedAt = DateTime.UtcNow
                };
                db.SupplierDocuments.Add(doc);
                await db.SaveChangesAsync();
                docId = doc.Id;
            }

            // Document review: Verified, then Rejected
            var rev1 = await adminClient.PostAsJsonAsync(
                $"/api/admin/verifications/{supplier.SupplierId}/documents/{docId}/review",
                new DocumentReviewBodyDto { Decision = "Verified", Note = "Looks good" });
            Assert.Equal(HttpStatusCode.OK, rev1.StatusCode);

            var rev2 = await adminClient.PostAsJsonAsync(
                $"/api/admin/verifications/{supplier.SupplierId}/documents/{docId}/review",
                new DocumentReviewBodyDto { Decision = "Rejected", Note = "Blurry scan" });
            Assert.Equal(HttpStatusCode.OK, rev2.StatusCode);

            // Verify history has document type code ONLY (no file name) and AdminUserId
            var hist = await adminClient.GetFromJsonAsync<List<AuditHistoryItemDto>>($"/api/admin/verifications/{supplier.SupplierId}/history");
            Assert.NotNull(hist);
            var docHist = hist.First(h => h.Action == "DocumentRejected");
            Assert.Equal("TRADE_LICENCE", docHist.Remarks);
            Assert.Equal(admin.AdminUserId, docHist.PerformedByUserId);
            Assert.DoesNotContain("secret_trade_licence_2026.pdf", JsonSerializer.Serialize(hist));

            // Reject requires reason >= 10 chars
            var badRej = await adminClient.PostAsJsonAsync(
                $"/api/admin/verifications/{supplier.SupplierId}/reject",
                new RejectSupplierBodyDto { Reason = "short" });
            Assert.Equal(HttpStatusCode.BadRequest, badRej.StatusCode);

            // Valid reject -> sets Rejected and permanently locks supplier saves
            var okRej = await adminClient.PostAsJsonAsync(
                $"/api/admin/verifications/{supplier.SupplierId}/reject",
                new RejectSupplierBodyDto { Reason = "Compliance check failed due to unverifiable trade licence." });
            Assert.Equal(HttpStatusCode.OK, okRej.StatusCode);

            var lockedSave = await supClient.PutAsJsonAsync("/api/supplier/form/header", new HeaderSectionDto
            {
                SupplierName = "Should Be Locked"
            });
            Assert.Equal(HttpStatusCode.Forbidden, lockedSave.StatusCode);
            Assert.Contains("FORM_LOCKED", await lockedSave.Content.ReadAsStringAsync());
        }

        // ─── 8. Authorization & Section I Confidentiality Reflection Test ────────

        [Fact]
        public async Task Authorization_SupplierGets403_NoTokenGets401_OnAllAdminVerificationEndpoints()
        {
            var (supplier, supToken) = await SeedSupplierAsync("AUTH11", OverallStatus.FormSubmitted, submittedAt: DateTime.UtcNow);
            var supClient = CreateClient(supToken);
            var anonClient = CreateClient(null);

            var getEndpoints = new[]
            {
                "/api/admin/verifications/dashboard-stats",
                "/api/admin/verifications/submitted",
                $"/api/admin/verifications/{supplier.SupplierId}/full-dossier",
                $"/api/admin/verifications/{supplier.SupplierId}/history",
                $"/api/admin/verifications/{supplier.SupplierId}/snapshots"
            };

            foreach (var url in getEndpoints)
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await supClient.GetAsync(url)).StatusCode);
                Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync(url)).StatusCode);
            }

            Assert.Equal(HttpStatusCode.Forbidden,
                (await supClient.PutAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/section-i", new SectionIDto())).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await supClient.PostAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/approve", new ApproveSupplierBodyDto())).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await supClient.PostAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/reject", new RejectSupplierBodyDto { Reason = "1234567890" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await supClient.PostAsJsonAsync($"/api/admin/verifications/{supplier.SupplierId}/request-info", new RequestInfoBodyDto { Details = "1234567890" })).StatusCode);
        }

        [Fact]
        public void ReflectionTest_SupplierResponseTypes_NeverExposeSectionIOrRiskFlags()
        {
            var sectionIPropertyNames = typeof(SectionIDto)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(p => p.Name)
                .Where(n => n is not ("Version" or "UpdatedAt" or "Date"))
                .Concat(new[] { "RiskFlags", "RiskFlagCount", "InternalVerification", "RejectionReason" })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var supplierDtoAssembly = typeof(FormStatusResponseDto).Assembly;
            var supplierDtoTypes = supplierDtoAssembly
                .GetTypes()
                .Where(t => t.IsClass && t.IsPublic &&
                            (t.Namespace?.StartsWith("KYC_eInvoiceHub.Business.DTOs.SupplierForm") == true ||
                             t == typeof(SupplierMeResponseDto) ||
                             t == typeof(SupplierLoginResponseDto)))
                .ToList();

            Assert.NotEmpty(supplierDtoTypes);

            foreach (var dtoType in supplierDtoTypes)
            {
                foreach (var prop in dtoType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (string.Equals(prop.Name, "AdminRemarks", StringComparison.OrdinalIgnoreCase))
                        continue;

                    Assert.False(
                        sectionIPropertyNames.Contains(prop.Name),
                        $"Supplier-facing DTO '{dtoType.Name}' must not contain Section I / Admin property '{prop.Name}'.");
                }
            }
        }
    }
}
