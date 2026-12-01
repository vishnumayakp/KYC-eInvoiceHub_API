using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace KYC_eInvoiceHub.Tests
{
    /// <summary>Test host: real pipeline (JWT + policies), SQL Server replaced by EF InMemory, fake JWT key.</summary>
    public class FormApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = "FormApi-" + Guid.NewGuid();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Jwt:Key", "TEST-ONLY-fake-signing-key-0123456789-abcdefghijklmnop");
            builder.UseSetting("Jwt:Issuer", "KYC_eInvoiceHub.API");
            builder.UseSetting("Jwt:Audience", "KYC_eInvoiceHub.Frontend");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=none;Database=none");

            builder.ConfigureTestServices(services =>
            {
                var toRemove = services.Where(d =>
                        d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                        d.ServiceType == typeof(DbContextOptions) ||
                        (d.ServiceType.IsGenericType &&
                         d.ServiceType.GetGenericTypeDefinition() == typeof(IDbContextOptionsConfiguration<>)))
                    .ToList();
                foreach (var d in toRemove) services.Remove(d);

                services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
            });
        }
    }

    public class SupplierFormEndpointTests : IClassFixture<FormApiFactory>
    {
        private readonly FormApiFactory _factory;

        public SupplierFormEndpointTests(FormApiFactory factory) => _factory = factory;

        private async Task<Supplier> Seed(string code, OverallStatus status, bool pwdChanged = true, int completed = 0)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var s = new Supplier
            {
                SupplierCode = code + "-" + Guid.NewGuid().ToString("N")[..6],
                Username = code + " user",
                PasswordHash = "hash-not-used",
                IsDefaultPassword = !pwdChanged,
                OverallStatus = status
            };
            var i = 0;
            foreach (var c in new[] { "HEADER", "A1", "A2", "A3", "B", "C", "D", "E", "F", "G", "H" })
                s.SectionStatuses.Add(new SupplierSectionStatus { SectionCode = c, Status = i++ < completed ? SectionStatus.Completed : SectionStatus.NotStarted });
            db.Suppliers.Add(s);
            await db.SaveChangesAsync();
            return s;
        }

        private string TokenFor(Supplier s)
        {
            using var scope = _factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<IJwtTokenService>().GenerateSupplierToken(s).Token;
        }

        private async Task<(HttpStatusCode Code, string Body)> Get(string url, string? token)
        {
            var client = _factory.CreateClient();
            if (token != null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var res = await client.GetAsync(url);
            return (res.StatusCode, await res.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task TwoSuppliers_EachSeesOnlyOwnData()
        {
            var a = await Seed("SUPA", OverallStatus.Draft, completed: 2);
            var b = await Seed("SUPB", OverallStatus.UnderAdminReview, completed: 7);

            var (codeA, bodyA) = await Get("/api/supplier/form", TokenFor(a));
            var (codeB, bodyB) = await Get("/api/supplier/form", TokenFor(b));
            var (_, statusA) = await Get("/api/supplier/form/status", TokenFor(a));
            var (_, statusB) = await Get("/api/supplier/form/status", TokenFor(b));

            Assert.Equal(HttpStatusCode.OK, codeA);
            Assert.Equal(HttpStatusCode.OK, codeB);
            using var ja = JsonDocument.Parse(bodyA);
            using var jb = JsonDocument.Parse(bodyB);
            Assert.Equal(a.SupplierCode, ja.RootElement.GetProperty("supplierCode").GetString());
            Assert.Equal(b.SupplierCode, jb.RootElement.GetProperty("supplierCode").GetString());
            Assert.DoesNotContain(b.SupplierCode, bodyA);
            Assert.DoesNotContain(a.SupplierCode, bodyB);

            using var sa = JsonDocument.Parse(statusA);
            using var sb = JsonDocument.Parse(statusB);
            Assert.Equal(2, sa.RootElement.GetProperty("completedCount").GetInt32());
            Assert.Equal(7, sb.RootElement.GetProperty("completedCount").GetInt32());
        }

        [Fact]
        public async Task SupplierIdInQueryString_IsIgnored()
        {
            var a = await Seed("SUPQ", OverallStatus.Draft);
            var b = await Seed("SUPR", OverallStatus.Draft);

            var (_, body) = await Get($"/api/supplier/form?supplierId={b.SupplierId}", TokenFor(a));

            using var j = JsonDocument.Parse(body);
            Assert.Equal(a.SupplierCode, j.RootElement.GetProperty("supplierCode").GetString());
        }

        [Fact]
        public async Task Responses_NeverContainSectionIOrPasswordData()
        {
            var s = await Seed("SUPI", OverallStatus.AdditionalInformationRequired);
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.SupplierInternalVerifications.Add(new SupplierInternalVerification { SupplierId = s.SupplierId });
                await db.SaveChangesAsync();
            }

            foreach (var url in new[] { "/api/supplier/form", "/api/supplier/form/status" })
            {
                var (code, body) = await Get(url, TokenFor(s));
                Assert.Equal(HttpStatusCode.OK, code);
                var lower = body.ToLowerInvariant();
                Assert.DoesNotContain("internalverification", lower);
                Assert.DoesNotContain("password", lower);
                Assert.DoesNotContain("\"sectioncode\": \"i\"", lower);
                using var j = JsonDocument.Parse(body);
                var codes = j.RootElement.GetProperty("sections").EnumerateArray()
                    .Select(e => e.GetProperty("sectionCode").GetString()).ToList();
                Assert.Equal(11, codes.Count);
                Assert.DoesNotContain("I", codes);
            }
        }

        [Theory]
        [InlineData(OverallStatus.FormSubmitted, false)]
        [InlineData(OverallStatus.UnderAdminReview, false)]
        [InlineData(OverallStatus.Approved, true)]
        [InlineData(OverallStatus.Rejected, true)]
        [InlineData(OverallStatus.Draft, false)]
        public async Task Form_IsLocked_PerStatus_AndCanSubmitAlwaysFalse(OverallStatus status, bool locked)
        {
            var s = await Seed("SUPL", status, completed: 11);

            var (_, form) = await Get("/api/supplier/form", TokenFor(s));
            var (_, st) = await Get("/api/supplier/form/status", TokenFor(s));

            using var jf = JsonDocument.Parse(form);
            using var js = JsonDocument.Parse(st);
            Assert.Equal(locked, jf.RootElement.GetProperty("isLocked").GetBoolean());
            Assert.False(js.RootElement.GetProperty("canSubmit").GetBoolean());
            Assert.Equal(11, js.RootElement.GetProperty("totalSections").GetInt32());
        }

        [Theory]
        [InlineData("/api/supplier/form")]
        [InlineData("/api/supplier/form/status")]
        public async Task RestrictedToken_PasswordNotChanged_Gets403(string url)
        {
            var s = await Seed("SUPD", OverallStatus.Draft, pwdChanged: false);
            var (code, _) = await Get(url, TokenFor(s));
            Assert.Equal(HttpStatusCode.Forbidden, code);
        }

        [Theory]
        [InlineData("/api/supplier/form")]
        [InlineData("/api/supplier/form/status")]
        public async Task NoToken_Gets401(string url)
        {
            var (code, _) = await Get(url, null);
            Assert.Equal(HttpStatusCode.Unauthorized, code);
        }

        [Fact]
        public async Task AdminToken_Gets403()
        {
            using var scope = _factory.Services.CreateScope();
            var token = scope.ServiceProvider.GetRequiredService<IJwtTokenService>()
                .GenerateAdminToken(new AdminUser { AdminUserId = 1, Username = "admin", Email = "a@example.com" }).Token;
            var (code, _) = await Get("/api/supplier/form/status", token);
            Assert.Equal(HttpStatusCode.Forbidden, code);
        }

        [Fact]
        public async Task SupplierMe_ReusesCompletionLogic()
        {
            var s = await Seed("SUPM", OverallStatus.Draft, completed: 5);
            var (code, body) = await Get("/api/supplier/me", TokenFor(s));
            Assert.Equal(HttpStatusCode.OK, code);
            using var j = JsonDocument.Parse(body);
            Assert.Equal(45, j.RootElement.GetProperty("completionPercent").GetInt32());
            Assert.Equal(5, j.RootElement.GetProperty("completedCount").GetInt32());
        }
    }
}
