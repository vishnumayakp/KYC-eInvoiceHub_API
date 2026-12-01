using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.Tests
{
    public class FormProgressServiceTests
    {
        private static AppDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        private static List<SupplierSectionStatus> Rows(int completed, int saved = 0)
        {
            var codes = FormProgressService.OrderedSectionCodes;
            return codes.Select((c, i) => new SupplierSectionStatus
            {
                SectionCode = c,
                Status = i < completed ? SectionStatus.Completed
                       : i < completed + saved ? SectionStatus.Saved
                       : SectionStatus.NotStarted
            }).ToList();
        }

        private static async Task<Supplier> SeedSupplier(AppDbContext ctx, string code, OverallStatus status = OverallStatus.Draft,
            int completed = 0, bool allRows = true)
        {
            var s = new Supplier { SupplierCode = code, Username = code + "-user", PasswordHash = "x", IsDefaultPassword = false, OverallStatus = status };
            if (allRows) foreach (var r in Rows(completed)) s.SectionStatuses.Add(r);
            ctx.Suppliers.Add(s);
            await ctx.SaveChangesAsync();
            return s;
        }

        [Fact]
        public void CalculateCompletion_ZeroOfEleven_IsZeroPercent()
        {
            var r = FormProgressService.CalculateCompletion(Rows(0));
            Assert.Equal(0, r.CompletedCount);
            Assert.Equal(0, r.CompletionPercent);
            Assert.Equal(11, r.TotalSections);
        }

        [Fact]
        public void CalculateCompletion_ElevenOfEleven_IsHundredPercent()
        {
            var r = FormProgressService.CalculateCompletion(Rows(11));
            Assert.Equal(11, r.CompletedCount);
            Assert.Equal(100, r.CompletionPercent);
        }

        [Theory]
        [InlineData(1, 9)]
        [InlineData(5, 45)]
        [InlineData(6, 55)]
        [InlineData(10, 91)]
        public void CalculateCompletion_Partial_IsRounded(int completed, int expectedPercent)
        {
            Assert.Equal(expectedPercent, FormProgressService.CalculateCompletion(Rows(completed)).CompletionPercent);
        }

        [Fact]
        public void CalculateCompletion_SavedSectionsDoNotCount()
        {
            var r = FormProgressService.CalculateCompletion(Rows(completed: 2, saved: 5));
            Assert.Equal(2, r.CompletedCount);
            Assert.Equal(18, r.CompletionPercent);
        }

        [Fact]
        public void GetMissingSections_ReturnsNonCompletedInFormOrder_WithTitles()
        {
            var missing = FormProgressService.GetMissingSections(Rows(completed: 9));
            Assert.Equal(new[] { "G", "H" }, missing.Select(m => m.SectionCode).ToArray());
            Assert.Equal(new[] { "Documents", "Declaration & Consent" }, missing.Select(m => m.Title).ToArray());
        }

        [Fact]
        public void BuildSections_NeverContainsSectionI()
        {
            var sections = FormProgressService.BuildSections(Rows(3));
            Assert.Equal(11, sections.Count);
            Assert.DoesNotContain(sections, s => s.SectionCode == "I");
            Assert.Equal("Initial Information", sections[0].Title);
        }

        [Fact]
        public async Task EnsureSectionStatuses_CreatesMissingNotStartedRows_AndKeepsExisting()
        {
            using var ctx = CreateContext();
            var s = await SeedSupplier(ctx, "OLD1", allRows: false);
            ctx.SupplierSectionStatuses.Add(new SupplierSectionStatus { SupplierId = s.SupplierId, SectionCode = "A1", Status = SectionStatus.Completed });
            await ctx.SaveChangesAsync();

            var rows = await new FormProgressService(ctx).EnsureSectionStatusesAsync(s.SupplierId);

            Assert.Equal(11, rows.Count);
            var persisted = await ctx.SupplierSectionStatuses.Where(r => r.SupplierId == s.SupplierId).ToListAsync();
            Assert.Equal(11, persisted.Count);
            Assert.Equal(SectionStatus.Completed, persisted.Single(r => r.SectionCode == "A1").Status);
            Assert.All(persisted.Where(r => r.SectionCode != "A1"), r => Assert.Equal(SectionStatus.NotStarted, r.Status));
        }

        [Fact]
        public async Task GetFormStatus_CanSubmitAlwaysFalse_EvenWhenAllComplete_AndAdminRemarksNull()
        {
            using var ctx = CreateContext();
            var s = await SeedSupplier(ctx, "FULL", completed: 11);

            var status = await new FormProgressService(ctx).GetFormStatusAsync(s.SupplierId);

            Assert.Equal(100, status.CompletionPercent);
            Assert.Empty(status.MissingSections);
            Assert.False(status.CanSubmit);
            Assert.Null(status.AdminRemarks);
        }

        [Fact]
        public async Task GetFormStatus_AdditionalInfoRequired_AdminRemarksStillNullInThisPhase()
        {
            using var ctx = CreateContext();
            var s = await SeedSupplier(ctx, "AIR", OverallStatus.AdditionalInformationRequired);
            ctx.SupplierInternalVerifications.Add(new SupplierInternalVerification { SupplierId = s.SupplierId });
            await ctx.SaveChangesAsync();

            var status = await new FormProgressService(ctx).GetFormStatusAsync(s.SupplierId);

            Assert.Equal("AdditionalInformationRequired", status.OverallStatus);
            Assert.Null(status.AdminRemarks);
        }

        [Theory]
        [InlineData(OverallStatus.FormSubmitted, false)]
        [InlineData(OverallStatus.UnderAdminReview, false)]
        [InlineData(OverallStatus.Approved, true)]
        [InlineData(OverallStatus.Draft, false)]
        [InlineData(OverallStatus.FormCompleted, false)]
        [InlineData(OverallStatus.AdditionalInformationRequired, false)]
        [InlineData(OverallStatus.Rejected, true)]
        public async Task GetFormSkeleton_IsLocked_ForSubmittedReviewApproved(OverallStatus overall, bool expectedLocked)
        {
            using var ctx = CreateContext();
            var s = await SeedSupplier(ctx, "LCK", overall);

            var form = await new FormProgressService(ctx).GetFormSkeletonAsync(s.SupplierId);

            Assert.Equal(expectedLocked, form.IsLocked);
        }

        [Fact]
        public async Task GetFormSkeleton_SupplierName_FallsBackToUsername_ThenUsesHeader()
        {
            using var ctx = CreateContext();
            var s = await SeedSupplier(ctx, "NAME");
            var svc = new FormProgressService(ctx);

            var before = await svc.GetFormSkeletonAsync(s.SupplierId);
            Assert.Equal("NAME-user", before.SupplierName);
            Assert.Equal("Safari Hypermarket LLC", before.RecipientCustomer);

            ctx.SupplierHeaderInformation.Add(new SupplierHeaderInformation { SupplierId = s.SupplierId, SupplierName = "Al Noor Trading LLC" });
            await ctx.SaveChangesAsync();

            var after = await svc.GetFormSkeletonAsync(s.SupplierId);
            Assert.Equal("Al Noor Trading LLC", after.SupplierName);
        }

        [Fact]
        public async Task GetFormStatus_UnknownSupplier_Throws()
        {
            using var ctx = CreateContext();
            await Assert.ThrowsAsync<KeyNotFoundException>(() => new FormProgressService(ctx).GetFormStatusAsync(999));
        }
    }
}
