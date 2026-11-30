// SupplierAuthTests.cs
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.Business.DTOs.Auth;
using Xunit;

namespace KYC_eInvoiceHub.Tests
{
    public class SupplierAuthTests
    {
        private AppDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var context = new AppDbContext(options);
            // Seed an admin for CreatedByAdminId, not needed for login but helpful
            context.AdminUsers.Add(new AdminUser { AdminUserId = 1, Username = "admin", Email = "admin@example.com", PasswordHash = "hash", IsActive = true });
            context.SaveChanges();
            return context;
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

        private Mock<IEmailService> CreateEmailService(bool success = true)
        {
            var mock = new Mock<IEmailService>();
            mock.Setup(s => s.SendCredentialsEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(success);
            return mock;
        }

        private IJwtTokenService CreateJwtService()
        {
            var mock = new Mock<IJwtTokenService>();
            mock.Setup(s => s.GenerateSupplierToken(It.IsAny<Supplier>()))
                .Returns(("test-token", DateTime.UtcNow.AddHours(1)));
            mock.Setup(s => s.GenerateAdminToken(It.IsAny<AdminUser>()))
                .Returns(("admin-token", DateTime.UtcNow.AddHours(1)));
            return mock.Object;
        }

        private AuthService GetService(AppDbContext context, IJwtTokenService? jwt = null)
        {
            var logger = Mock.Of<ILogger<AuthService>>();
            var cfg = CreateConfiguration();
            return new AuthService(context, jwt ?? CreateJwtService(), cfg, logger);
        }

        private Supplier CreateSupplier(AppDbContext ctx, string code, string password, bool isActive = true, bool isDefault = true, DateTime? tempExpiry = null)
        {
            var hash = BCrypt.Net.BCrypt.HashPassword(password, 11);
            var supplier = new Supplier
            {
                SupplierCode = code,
                Username = "user",
                Email = "supplier@example.com",
                PasswordHash = hash,
                IsActive = isActive,
                IsDefaultPassword = isDefault,
                TempPasswordExpiresAt = tempExpiry ?? DateTime.UtcNow.AddDays(7),
                FailedLoginCount = 0,
                LockoutEnd = null,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            ctx.Suppliers.Add(supplier);
            ctx.SaveChanges();
            return supplier;
        }

        [Fact]
        public async Task SupplierLogin_ValidCredentials_ReturnsSuccess()
        {
            var ctx = CreateContext();
            var password = "StrongPwd1!";
            var supplier = CreateSupplier(ctx, "SUP123", password);
            var service = GetService(ctx);

            var dto = new SupplierLoginRequestDto { SupplierCode = "SUP123", Password = password };
            var result = await service.SupplierLoginAsync(dto);
            Assert.True(result.IsSuccess);
            Assert.Equal(200, result.StatusCode);
            Assert.Equal("test-token", result.Response?.Token);
        }

        [Fact]
        public async Task SupplierLogin_WrongPassword_ReturnsUnauthorized()
        {
            var ctx = CreateContext();
            var supplier = CreateSupplier(ctx, "SUP124", "CorrectPwd123");
            var service = GetService(ctx);
            var dto = new SupplierLoginRequestDto { SupplierCode = "SUP124", Password = "WrongPwd" };
            var result = await service.SupplierLoginAsync(dto);
            Assert.False(result.IsSuccess);
            Assert.Equal(401, result.StatusCode);
        }

        [Fact]
        public async Task SupplierLogin_UnknownId_ReturnsUnauthorized()
        {
            var ctx = CreateContext();
            var service = GetService(ctx);
            var dto = new SupplierLoginRequestDto { SupplierCode = "NOPE", Password = "Anything" };
            var result = await service.SupplierLoginAsync(dto);
            Assert.False(result.IsSuccess);
            Assert.Equal(401, result.StatusCode);
        }

        [Fact]
        public async Task SupplierLogin_Inactive_ReturnsUnauthorized()
        {
            var ctx = CreateContext();
            var supplier = CreateSupplier(ctx, "SUP125", "Pwd123", isActive: false);
            var service = GetService(ctx);
            var dto = new SupplierLoginRequestDto { SupplierCode = "SUP125", Password = "Pwd123" };
            var result = await service.SupplierLoginAsync(dto);
            Assert.False(result.IsSuccess);
            Assert.Equal(401, result.StatusCode);
        }

        [Fact]
        public async Task SupplierLogin_ExpiredTempPassword_ReturnsForbidden()
        {
            var ctx = CreateContext();
            var supplier = CreateSupplier(ctx, "SUP126", "Pwd123", isDefault: true, tempExpiry: DateTime.UtcNow.AddDays(-1));
            var service = GetService(ctx);
            var dto = new SupplierLoginRequestDto { SupplierCode = "SUP126", Password = "Pwd123" };
            var result = await service.SupplierLoginAsync(dto);
            Assert.False(result.IsSuccess);
            Assert.Equal(403, result.StatusCode);
            Assert.Equal("TEMP_PASSWORD_EXPIRED", result.ErrorCode);
        }

        [Fact]
        public async Task SupplierLogin_LockoutAfterMaxAttempts_ReturnsTooManyRequests()
        {
            var ctx = CreateContext();
            var supplier = CreateSupplier(ctx, "SUP127", "Pwd123");
            var service = GetService(ctx);
            var dto = new SupplierLoginRequestDto { SupplierCode = "SUP127", Password = "Wrong" };
            for (int i = 0; i < 5; i++)
            {
                await service.SupplierLoginAsync(dto);
            }
            var result = await service.SupplierLoginAsync(dto);
            Assert.False(result.IsSuccess);
            Assert.Equal(429, result.StatusCode);
            Assert.Equal("ACCOUNT_LOCKED", result.ErrorCode);
        }

        [Fact]
        public async Task SupplierLogin_SuccessResetsFailedCountAndLockout()
        {
            var ctx = CreateContext();
            var supplier = CreateSupplier(ctx, "SUP128", "Pwd123");
            var service = GetService(ctx);
            var wrongDto = new SupplierLoginRequestDto { SupplierCode = "SUP128", Password = "Wrong" };
            await service.SupplierLoginAsync(wrongDto);
            await service.SupplierLoginAsync(wrongDto);
            var correctDto = new SupplierLoginRequestDto { SupplierCode = "SUP128", Password = "Pwd123" };
            var result = await service.SupplierLoginAsync(correctDto);
            Assert.True(result.IsSuccess);
            var refreshed = await ctx.Suppliers.FirstAsync();
            Assert.Equal(0, refreshed.FailedLoginCount);
            Assert.Null(refreshed.LockoutEnd);
        }
    }
}
