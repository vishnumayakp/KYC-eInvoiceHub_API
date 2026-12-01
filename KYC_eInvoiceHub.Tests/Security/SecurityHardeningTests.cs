using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using ClosedXML.Excel;
using KYC_eInvoiceHub.API.Controllers;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace KYC_eInvoiceHub.Tests.Security
{
    public class SecurityHardeningTests : IClassFixture<FormApiFactory>
    {
        private readonly FormApiFactory _factory;

        public SecurityHardeningTests(FormApiFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public void EndpointInventory_EveryActionHasExplicitAuthorize_OrApprovedAllowAnonymous()
        {
            var approvedAnonymous = new HashSet<string>(StringComparer.Ordinal)
            {
                "AuthController.AdminLogin",
                "AuthController.SupplierLogin",
                "HealthController.Get"
            };

            var apiAssembly = typeof(AdminVerificationsController).Assembly;
            var controllers = apiAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t));

            foreach (var controller in controllers)
            {
                var ctrlAuth = controller.GetCustomAttribute<AuthorizeAttribute>(inherit: true);
                var actions = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

                foreach (var action in actions)
                {
                    var key = $"{controller.Name}.{action.Name}";
                    var hasAllowAnon = action.GetCustomAttribute<AllowAnonymousAttribute>() != null;
                    var hasAuth = action.GetCustomAttribute<AuthorizeAttribute>() != null || ctrlAuth != null;

                    if (hasAllowAnon)
                    {
                        Assert.Contains(key, approvedAnonymous);
                    }
                    else
                    {
                        Assert.True(hasAuth, $"Action {key} is missing an explicit [Authorize] attribute.");
                    }
                }
            }
        }

        [Fact]
        public async Task RestrictedPrePasswordChangeToken_CannotAccessSupplierFormEndpoints()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var sup = new Supplier
            {
                SupplierCode = $"SEC-RES-{Guid.NewGuid():N}"[..12],
                Username = $"sec_res_{Guid.NewGuid():N}"[..16],
                PasswordHash = "x",
                IsDefaultPassword = true,
                IsActive = true
            };
            db.Suppliers.Add(sup);
            await db.SaveChangesAsync();

            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", jwt.GenerateSupplierToken(sup).Token);

            var restrictedUrls = new[]
            {
                "/api/supplier/form",
                "/api/supplier/form/status",
                "/api/supplier/form/section-g",
                "/api/supplier/me"
            };

            foreach (var url in restrictedUrls)
            {
                var res = await client.GetAsync(url);
                Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
            }
        }

        [Fact]
        public async Task SecurityHeaders_ArePresentOnApiResponses_AndServerHeadersRemoved()
        {
            var client = _factory.CreateClient();
            var res = await client.GetAsync("/api/health");

            Assert.True(res.Headers.Contains("X-Content-Type-Options"));
            Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").First());
            Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").First());
            Assert.True(res.Headers.Contains("Referrer-Policy"));
            Assert.True(res.Headers.Contains("Permissions-Policy"));
            Assert.Contains("frame-ancestors 'none'", res.Headers.GetValues("Content-Security-Policy").First());
            Assert.False(res.Headers.Contains("X-Powered-By"));
        }

        [Fact]
        public async Task RateLimiter_RapidLoginAttempts_Returns429TooManyRequests()
        {
            var customFactory = _factory.WithWebHostBuilder(b =>
            {
                b.UseSetting("RateLimiting:AuthPermitLimit", "3");
            });

            var client = customFactory.CreateClient();
            var got429 = false;
            for (int i = 0; i < 6; i++)
            {
                var res = await client.PostAsJsonAsync("/api/auth/admin/login", new
                {
                    usernameOrEmail = "nonexistent_rate_limit",
                    password = "WrongPassword@1"
                });
                if (res.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    got429 = true;
                    break;
                }
            }

            Assert.True(got429, "Expected built-in RateLimiter to return 429 TooManyRequests on rapid login attempts.");
        }

        [Fact]
        public async Task ExportCredentials_EscapesFormulaLeadingCharacters()
        {
            var opts = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"SecExport_{Guid.NewGuid()}")
                .Options;
            using var db = new AppDbContext(opts);
            var svc = new SupplierAccountService(
                db,
                Mock.Of<IEmailService>(),
                new ConfigurationBuilder().Build(),
                Mock.Of<ILogger<SupplierAccountService>>());

            var bytes = await svc.ExportCredentialsToExcelAsync(new List<ExportCredentialItemDto>
            {
                new() { SupplierCode = "=CMD|'/C calc'!A0", Username = "+SUM(A1:A2)", Email = "-bad@x.ae", TemporaryPassword = "@Pass123!", EmailStatus = "Sent" }
            });

            using var ms = new MemoryStream(bytes);
            using var wb = new XLWorkbook(ms);
            var ws = wb.Worksheets.First();
            for (int col = 1; col <= 4; col++)
            {
                var cell = ws.Cell(2, col);
                Assert.False(cell.HasFormula);
                Assert.True(cell.Style.IncludeQuotePrefix || cell.GetString().StartsWith("'"),
                    $"Column {col} should be escaped as text with a leading quote prefix.");
            }
        }

        [Fact]
        public async Task Cors_DisallowedOrigin_DoesNotReceiveAllowOriginHeader()
        {
            var client = _factory.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/health");
            req.Headers.Add("Origin", "https://evil.example.com");

            var res = await client.SendAsync(req);
            Assert.False(res.Headers.Contains("Access-Control-Allow-Origin"));
        }

        [Fact]
        public void MassAssignment_SupplierRequestDtos_NeverContainProtectedFields()
        {
            var forbidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "IsDefaultPassword", "IsActive", "OverallStatus", "SupplierId", "PasswordHash", "Role"
            };

            var dtoTypes = typeof(KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections.SectionA1Dto).Assembly
                .GetTypes()
                .Where(t => t.IsClass && t.Namespace != null &&
                            t.Namespace.StartsWith("KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections", StringComparison.Ordinal));

            foreach (var dto in dtoTypes)
            {
                foreach (var prop in dto.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    Assert.DoesNotContain(prop.Name, forbidden);
                }
            }
        }

        [Fact]
        public async Task LogLeakage_LoginAndSubmission_NeverLogPasswordsOrTokens()
        {
            var logMessages = new List<string>();
            var mockLogger = new Mock<ILogger<AuthService>>();
            mockLogger.Setup(l => l.Log(
                It.IsAny<LogLevel>(),
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()))
                .Callback(new InvocationAction(inv =>
                {
                    logMessages.Add(inv.Arguments[2]?.ToString() ?? string.Empty);
                }));

            var opts = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"SecLog_{Guid.NewGuid()}")
                .Options;
            using var db = new AppDbContext(opts);
            var secretPwd = "UltraSecretPwd#9988";
            db.Suppliers.Add(new Supplier
            {
                SupplierCode = "SEC-LOG",
                Username = "sec_log",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(secretPwd, 11),
                IsDefaultPassword = false,
                IsActive = true
            });
            await db.SaveChangesAsync();

            var cfg = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = "SuperSecretTestSigningKey_AtLeast32BytesLong_2026!",
                    ["Jwt:Issuer"] = "KYC_eInvoiceHub.API",
                    ["Jwt:Audience"] = "KYC_eInvoiceHub.Frontend",
                    ["Jwt:ExpiryMinutes"] = "60"
                }).Build();

            var auth = new AuthService(db, new JwtTokenService(cfg), cfg, mockLogger.Object);
            var res = await auth.SupplierLoginAsync(new KYC_eInvoiceHub.Business.DTOs.Auth.SupplierLoginRequestDto
            {
                SupplierCode = "SEC-LOG",
                Password = secretPwd
            });
            Assert.True(res.IsSuccess);

            foreach (var msg in logMessages)
            {
                Assert.DoesNotContain(secretPwd, msg);
                Assert.DoesNotContain(res.Response!.Token, msg);
            }
        }
    }
}
