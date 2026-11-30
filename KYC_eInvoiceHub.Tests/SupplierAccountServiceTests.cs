// SupplierAccountServiceTests.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using Xunit;

namespace KYC_eInvoiceHub.Tests
{
    public class SupplierAccountServiceTests
    {
        private AppDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var ctx = new AppDbContext(options);
            // Seed a dummy admin for CreatedByAdminId (optional)
            ctx.AdminUsers.Add(new AdminUser { AdminUserId = 1, Username = "admin", Email = "admin@example.com", PasswordHash = "hash", IsActive = true });
            ctx.SaveChanges();
            return ctx;
        }

        private IConfiguration CreateConfiguration()
        {
            var dict = new Dictionary<string, string?>
            {
                {"SupplierPortal:TempPasswordExpiryDays", "7"},
                {"SupplierPortal:MaxFailedAttempts", "5"},
                {"SupplierPortal:LockoutMinutes", "15"}
            };
            return new ConfigurationBuilder()
                .AddInMemoryCollection(dict)
                .Build();
        }

        private Mock<IEmailService> CreateEmailService(bool succeed = true)
        {
            var mock = new Mock<IEmailService>();
            mock.Setup(s => s.SendCredentialsEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(succeed);
            return mock;
        }

        private SupplierAccountService GetService(AppDbContext ctx, IEmailService? emailService = null)
        {
            var logger = Mock.Of<ILogger<SupplierAccountService>>();
            var cfg = CreateConfiguration();
            return new SupplierAccountService(ctx, emailService ?? CreateEmailService().Object, cfg, logger);
        }

        // Helper to extract BCrypt hash verification
        private bool IsBcryptHash(string hash)
        {
            return hash.StartsWith("$2a$") || hash.StartsWith("$2b$") || hash.StartsWith("$2y$");
        }

        [Fact]
        public async Task CreateAsync_Valid_ReturnsCreatedCredentials_AndCreatesRows()
        {
            var ctx = CreateContext();
            var service = GetService(ctx);
            var result = await service.CreateAsync(" SUP001 ", "UserOne", "user@example.com", adminId: 1);

            Assert.NotNull(result);
            Assert.Equal("SUP001", result.SupplierCode);
            Assert.Equal("UserOne", result.Username);
            Assert.Equal("user@example.com", result.Email);
            Assert.False(string.IsNullOrEmpty(result.TemporaryPassword));
            Assert.Equal("Sent", result.EmailStatus);

            // Verify supplier entity
            var supplier = await ctx.Suppliers.FirstAsync();
            Assert.Equal("SUP001", supplier.SupplierCode);
            Assert.Equal("UserOne", supplier.Username);
            Assert.Equal("user@example.com", supplier.Email);
            Assert.True(supplier.IsDefaultPassword);
            Assert.True(IsBcryptHash(supplier.PasswordHash), "Password must be stored as BCrypt hash");

            // 11 SectionStatus rows
            Assert.Equal(11, supplier.SectionStatuses.Count);

            // History entry
            Assert.Contains(supplier.SubmissionHistory, h => h.Action == "AccountCreated");
        }

        [Fact]
        public async Task CreateAsync_DuplicateCode_ThrowsInvalidOperationException()
        {
            var ctx = CreateContext();
            var service = GetService(ctx);
            await service.CreateAsync("Dup001", "First", "first@example.com", null);
            Func<Task> act = async () => await service.CreateAsync(" dup001 ", "Second", "second@example.com", null);
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(act);
            Assert.Equal("Supplier ID 'dup001' already exists.", ex.Message);
        }

        [Fact]
        public async Task CreateAsync_MissingCode_ThrowsArgumentException()
        {
            var ctx = CreateContext();
            var service = GetService(ctx);
            Func<Task> act = async () => await service.CreateAsync("   ", "User", "user@example.com", null);
            var ex = await Assert.ThrowsAsync<ArgumentException>(act);
            Assert.Matches("Supplier ID / Code is required.*", ex.Message);
        }

        [Fact]
        public async Task CreateAsync_MissingUsername_ThrowsArgumentException()
        {
            var ctx = CreateContext();
            var service = GetService(ctx);
            Func<Task> act = async () => await service.CreateAsync("NEW001", "   ", "u@example.com", null);
            var ex = await Assert.ThrowsAsync<ArgumentException>(act);
            Assert.Matches("Username is required.*", ex.Message);
        }

        [Fact]
        public async Task CreateAsync_InvalidEmail_ThrowsArgumentException()
        {
            var ctx = CreateContext();
            var service = GetService(ctx);
            Func<Task> act = async () => await service.CreateAsync("NEW002", "User", "invalid-email", null);
            var ex = await Assert.ThrowsAsync<ArgumentException>(act);
            Assert.Matches("Invalid email format.*", ex.Message);
        }

        [Fact]
        public async Task CreateAsync_PasswordIsGenerated_StoredAsBcryptHash_AndIsDefaultPasswordTrue()
        {
            var ctx = CreateContext();
            var service = GetService(ctx);
            var result = await service.CreateAsync("PWD001", "PwdUser", null, null);
            var supplier = await ctx.Suppliers.FirstAsync();
            // Temp password length 8
            Assert.Equal(8, result.TemporaryPassword.Length);
            // Verify hash exists
            Assert.True(IsBcryptHash(supplier.PasswordHash));
            Assert.True(supplier.IsDefaultPassword);
        }

        [Fact]
        public async Task CreateAsync_EmailFailure_DoesNotFailCreation_AndSetsStatusFailed()
        {
            var ctx = CreateContext();
            var emailMock = CreateEmailService(succeed: false);
            var service = GetService(ctx, emailMock.Object);
            var result = await service.CreateAsync("EMFAIL001", "User", "fail@example.com", null);
            Assert.Equal("Failed", result.EmailStatus);
            var supplier = await ctx.Suppliers.FirstAsync();
            Assert.Equal(KYC_eInvoiceHub.DataAccess.Enums.CredentialsEmailStatus.Failed, supplier.CredentialsEmailStatus);
        }

        [Fact]
        public async Task ResetPasswordAsync_GeneratesNewTempPassword_AndSetsIsDefaultPasswordTrue()
        {
            var ctx = CreateContext();
            var service = GetService(ctx);
            // First create a supplier
            var created = await service.CreateAsync("RST001", "ResetUser", "reset@example.com", null);
            var supplier = await ctx.Suppliers.FirstAsync();
            // Reset password
            var resetResult = await service.ResetPasswordAsync(supplier.SupplierId, adminId: 1);
            Assert.NotNull(resetResult);
            Assert.Equal(8, resetResult.TemporaryPassword.Length);
            // Verify DB flags
            var refreshed = await ctx.Suppliers.FirstAsync();
            Assert.True(refreshed.IsDefaultPassword);
            Assert.True(IsBcryptHash(refreshed.PasswordHash));
        }
    }
}
