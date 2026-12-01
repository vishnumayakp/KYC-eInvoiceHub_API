using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using KYC_eInvoiceHub.Business.DTOs.Auth;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Moq;

namespace KYC_eInvoiceHub.Tests
{
    public class AuthAndJwtTests : IClassFixture<FormApiFactory>
    {
        private const string TestJwtKey = "SuperSecretTestSigningKey_AtLeast32BytesLong_2026!";
        private readonly FormApiFactory _factory;

        public AuthAndJwtTests(FormApiFactory factory)
        {
            _factory = factory;
        }

        private static IConfiguration BuildJwtConfig() =>
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = TestJwtKey,
                    ["Jwt:Issuer"] = "KYC_eInvoiceHub.API",
                    ["Jwt:Audience"] = "KYC_eInvoiceHub.Frontend",
                    ["Jwt:ExpiryMinutes"] = "60",
                    ["Auth:MaxFailedAttempts"] = "5",
                    ["Auth:LockoutMinutes"] = "15"
                })
                .Build();

        private static AppDbContext CreateInMemoryDb()
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"AuthUnit_{Guid.NewGuid()}")
                .Options;
            return new AppDbContext(opts);
        }

        [Fact]
        public async Task AdminLogin_ValidUsername_ValidEmail_WrongPassword_Unknown_Inactive()
        {
            using var db = CreateInMemoryDb();
            var hasher = new PasswordHasher<AdminUser>();
            var activeAdmin = new AdminUser
            {
                Username = "safari_admin",
                Email = "admin@safari.ae",
                IsActive = true
            };
            activeAdmin.PasswordHash = hasher.HashPassword(activeAdmin, "AdminPass@123");

            var inactiveAdmin = new AdminUser
            {
                Username = "inactive_admin",
                Email = "inactive@safari.ae",
                IsActive = false
            };
            inactiveAdmin.PasswordHash = hasher.HashPassword(inactiveAdmin, "AdminPass@123");

            db.AdminUsers.AddRange(activeAdmin, inactiveAdmin);
            await db.SaveChangesAsync();

            var cfg = BuildJwtConfig();
            var jwt = new JwtTokenService(cfg);
            var svc = new AuthService(db, jwt, cfg, Mock.Of<ILogger<AuthService>>());

            var byUser = await svc.AdminLoginAsync(new AdminLoginRequestDto
            {
                UsernameOrEmail = "safari_admin",
                Password = "AdminPass@123"
            });
            Assert.NotNull(byUser);
            Assert.False(string.IsNullOrWhiteSpace(byUser!.Token));
            Assert.Equal("Admin", byUser.Role);

            var byEmail = await svc.AdminLoginAsync(new AdminLoginRequestDto
            {
                UsernameOrEmail = "admin@safari.ae",
                Password = "AdminPass@123"
            });
            Assert.NotNull(byEmail);

            var wrongPwd = await svc.AdminLoginAsync(new AdminLoginRequestDto
            {
                UsernameOrEmail = "safari_admin",
                Password = "WrongPassword@1"
            });
            Assert.Null(wrongPwd);

            var unknown = await svc.AdminLoginAsync(new AdminLoginRequestDto
            {
                UsernameOrEmail = "nobody",
                Password = "AdminPass@123"
            });
            Assert.Null(unknown);

            var inactive = await svc.AdminLoginAsync(new AdminLoginRequestDto
            {
                UsernameOrEmail = "inactive_admin",
                Password = "AdminPass@123"
            });
            Assert.Null(inactive);
        }

        [Fact]
        public void JwtTokenService_ProducesExpectedClaims_Expiry_AndValidSignature()
        {
            var cfg = BuildJwtConfig();
            var jwt = new JwtTokenService(cfg);

            var admin = new AdminUser { AdminUserId = 42, Username = "adm", Email = "adm@safari.ae" };
            var (adminToken, adminExp) = jwt.GenerateAdminToken(admin);
            Assert.True(adminExp > DateTime.UtcNow.AddMinutes(55));

            var handler = new JwtSecurityTokenHandler();
            var validationParams = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = "KYC_eInvoiceHub.API",
                ValidAudience = "KYC_eInvoiceHub.Frontend",
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey)),
                ClockSkew = TimeSpan.Zero
            };

            var adminPrincipal = handler.ValidateToken(adminToken, validationParams, out _);
            Assert.Equal("42", adminPrincipal.FindFirstValue(ClaimTypes.NameIdentifier));
            Assert.Equal("Admin", adminPrincipal.FindFirstValue(ClaimTypes.Role));

            var supplier = new Supplier
            {
                SupplierId = 99,
                SupplierCode = "SUP-099",
                Username = "sup99",
                IsDefaultPassword = true
            };
            var (supToken, supExp) = jwt.GenerateSupplierToken(supplier);
            Assert.True(supExp > DateTime.UtcNow.AddMinutes(55));

            var supPrincipal = handler.ValidateToken(supToken, validationParams, out _);
            Assert.Equal("99", supPrincipal.FindFirstValue(ClaimTypes.NameIdentifier));
            Assert.Equal("Supplier", supPrincipal.FindFirstValue(ClaimTypes.Role));
            Assert.Equal("SUP-099", supPrincipal.FindFirstValue("supplierCode"));
            Assert.Equal("false", supPrincipal.FindFirstValue("pwdChanged"));
        }

        [Fact]
        public async Task ChangeDefaultPassword_ValidatesRules_UpgradesToken_AndInvalidatesOldPassword()
        {
            using var db = CreateInMemoryDb();
            var supplier = new Supplier
            {
                SupplierCode = "SUP-PWD",
                Username = "sup_pwd",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Temp@1234", workFactor: 11),
                IsDefaultPassword = true,
                IsActive = true,
                OverallStatus = OverallStatus.Draft
            };
            db.Suppliers.Add(supplier);
            await db.SaveChangesAsync();

            var cfg = BuildJwtConfig();
            var jwt = new JwtTokenService(cfg);
            var svc = new AuthService(db, jwt, cfg, Mock.Of<ILogger<AuthService>>());

            // Wrong current password
            await Assert.ThrowsAnyAsync<Exception>(() =>
                svc.ChangeDefaultPasswordAsync(supplier.SupplierId, new ChangeDefaultPasswordRequestDto
                {
                    CurrentPassword = "Wrong@1234",
                    NewPassword = "NewStrong@2026",
                    ConfirmPassword = "NewStrong@2026"
                }));

            // Same as old password
            await Assert.ThrowsAnyAsync<Exception>(() =>
                svc.ChangeDefaultPasswordAsync(supplier.SupplierId, new ChangeDefaultPasswordRequestDto
                {
                    CurrentPassword = "Temp@1234",
                    NewPassword = "Temp@1234",
                    ConfirmPassword = "Temp@1234"
                }));

            // Success
            var resp = await svc.ChangeDefaultPasswordAsync(supplier.SupplierId, new ChangeDefaultPasswordRequestDto
            {
                CurrentPassword = "Temp@1234",
                NewPassword = "NewStrong@2026",
                ConfirmPassword = "NewStrong@2026"
            });

            Assert.False(string.IsNullOrWhiteSpace(resp.Token));
            Assert.False(resp.IsDefaultPassword);

            // Old password stops working
            var oldLogin = await svc.SupplierLoginAsync(new SupplierLoginRequestDto
            {
                SupplierCode = "SUP-PWD",
                Password = "Temp@1234"
            });
            Assert.False(oldLogin.IsSuccess);

            // New password works
            var newLogin = await svc.SupplierLoginAsync(new SupplierLoginRequestDto
            {
                SupplierCode = "SUP-PWD",
                Password = "NewStrong@2026"
            });
            Assert.True(newLogin.IsSuccess);
        }

        [Fact]
        public async Task RequirePasswordChangedPolicy_BlocksRestrictedSupplier_AllowsFullSupplier_NeverBlocksAdmin()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var restrictedSupplier = new Supplier
            {
                SupplierCode = "SUP-RES",
                Username = "sup_res",
                PasswordHash = "x",
                IsDefaultPassword = true,
                IsActive = true
            };
            var fullSupplier = new Supplier
            {
                SupplierCode = "SUP-FULL",
                Username = "sup_full",
                PasswordHash = "x",
                IsDefaultPassword = false,
                IsActive = true
            };
            var admin = new AdminUser
            {
                Username = "adm_pol",
                Email = "admpol@safari.ae",
                PasswordHash = "x",
                IsActive = true
            };
            db.Suppliers.AddRange(restrictedSupplier, fullSupplier);
            db.AdminUsers.Add(admin);
            await db.SaveChangesAsync();

            var client = _factory.CreateClient();

            // Restricted supplier -> 403
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateSupplierToken(restrictedSupplier).Token);
            var resRestricted = await client.GetAsync("/api/supplier/form");
            Assert.Equal(HttpStatusCode.Forbidden, resRestricted.StatusCode);

            // Full supplier -> 200
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateSupplierToken(fullSupplier).Token);
            var resFull = await client.GetAsync("/api/supplier/form");
            Assert.Equal(HttpStatusCode.OK, resFull.StatusCode);

            // Admin on admin endpoint -> 200 (never blocked by RequirePasswordChanged)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAdminToken(admin).Token);
            var resAdmin = await client.GetAsync("/api/admin/verifications/dashboard-stats");
            Assert.Equal(HttpStatusCode.OK, resAdmin.StatusCode);
        }
    }
}
