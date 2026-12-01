using ClosedXML.Excel;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;

namespace KYC_eInvoiceHub.Tests
{
    public class SupplierManagementServiceTests
    {
        private static AppDbContext CreateContext()
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"SupplierMgmt_{Guid.NewGuid()}")
                .Options;
            return new AppDbContext(opts);
        }

        private static SupplierAccountService CreateService(AppDbContext ctx)
        {
            var email = new Mock<IEmailService>();
            email.Setup(e => e.SendCredentialsEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(true);
            var cfg = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["SupplierPortal:TempPasswordExpiryDays"] = "7" })
                .Build();
            return new SupplierAccountService(ctx, email.Object, cfg, Mock.Of<ILogger<SupplierAccountService>>());
        }

        [Fact]
        public async Task GetPagedAsync_FiltersBySearch_Status_Active_NeverLoggedIn_AndPagesCorrectly()
        {
            using var ctx = CreateContext();
            ctx.Suppliers.AddRange(
                new Supplier { SupplierCode = "SUP-A1", Username = "alpha", Email = "a@test.ae", PasswordHash = "x", IsActive = true, OverallStatus = OverallStatus.Draft, LastLoginAt = null },
                new Supplier { SupplierCode = "SUP-B2", Username = "beta", Email = "b@test.ae", PasswordHash = "x", IsActive = true, OverallStatus = OverallStatus.Approved, LastLoginAt = DateTime.UtcNow },
                new Supplier { SupplierCode = "SUP-C3", Username = "gamma", Email = "g@test.ae", PasswordHash = "x", IsActive = false, OverallStatus = OverallStatus.FormSubmitted, LastLoginAt = null });
            await ctx.SaveChangesAsync();

            var svc = CreateService(ctx);

            var bySearch = await svc.GetPagedAsync(1, 10, "beta", null, null, null);
            Assert.Equal(1, bySearch.TotalCount);
            Assert.Equal("SUP-B2", bySearch.Items[0].SupplierCode);

            var byStatus = await svc.GetPagedAsync(1, 10, null, "Approved", null, null);
            Assert.Equal(1, byStatus.TotalCount);

            var byActive = await svc.GetPagedAsync(1, 10, null, null, false, null);
            Assert.Equal(1, byActive.TotalCount);
            Assert.Equal("SUP-C3", byActive.Items[0].SupplierCode);

            var byNever = await svc.GetPagedAsync(1, 10, null, null, null, true);
            Assert.Equal(2, byNever.TotalCount);

            var paged = await svc.GetPagedAsync(2, 2, null, null, null, null);
            Assert.Equal(3, paged.TotalCount);
            Assert.Single(paged.Items);
        }

        [Fact]
        public async Task UpdateAsync_And_SetActiveStatusAsync_WorkAndHandleNotFound()
        {
            using var ctx = CreateContext();
            var sup = new Supplier
            {
                SupplierCode = "SUP-UPD",
                Username = "old_user",
                Email = "old@test.ae",
                PasswordHash = "x",
                IsActive = true
            };
            ctx.Suppliers.Add(sup);
            await ctx.SaveChangesAsync();

            var svc = CreateService(ctx);

            var updated = await svc.UpdateAsync(sup.SupplierId, new UpdateSupplierRequestDto
            {
                Username = "new_user",
                Email = "new@test.ae"
            }, adminId: 1);
            Assert.NotNull(updated);
            Assert.Equal("new_user", updated!.Username);
            Assert.Equal("new@test.ae", updated.Email);

            Assert.Null(await svc.UpdateAsync(99999, new UpdateSupplierRequestDto { Username = "x" }));

            Assert.True(await svc.SetActiveStatusAsync(sup.SupplierId, false, adminId: 1));
            var reloaded = await ctx.Suppliers.FindAsync(sup.SupplierId);
            Assert.False(reloaded!.IsActive);

            Assert.False(await svc.SetActiveStatusAsync(99999, true, adminId: 1));
        }

        [Fact]
        public async Task GenerateTemplate_And_ExportCredentials_ProduceValidWorkbooks()
        {
            using var ctx = CreateContext();
            var svc = CreateService(ctx);

            var templateBytes = await svc.GenerateTemplateAsync();
            Assert.NotEmpty(templateBytes);
            using (var ms = new MemoryStream(templateBytes))
            using (var wb = new XLWorkbook(ms))
            {
                var ws = wb.Worksheets.First();
                Assert.Equal("Supplier ID", ws.Cell(1, 1).GetString());
                Assert.Equal("Username", ws.Cell(1, 2).GetString());
            }

            var exportBytes = await svc.ExportCredentialsToExcelAsync(new List<ExportCredentialItemDto>
            {
                new() { SupplierCode = "SUP-001", Username = "user1", Email = "u1@test.ae", TemporaryPassword = "Temp@123" }
            });
            Assert.NotEmpty(exportBytes);
            using (var ms = new MemoryStream(exportBytes))
            using (var wb = new XLWorkbook(ms))
            {
                var ws = wb.Worksheets.First();
                Assert.Equal("SUP-001", ws.Cell(2, 1).GetString());
            }
        }
    }
}
