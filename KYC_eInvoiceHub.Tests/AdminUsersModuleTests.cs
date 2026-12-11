using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using KYC_eInvoiceHub.API.Controllers;
using KYC_eInvoiceHub.Business.DTOs.AdminUsers;
using KYC_eInvoiceHub.Business.DTOs.Auth;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KYC_eInvoiceHub.Tests
{
    public class AdminUsersModuleTests : IClassFixture<FormApiFactory>, IDisposable
    {
        private readonly WebApplicationFactory<Program> _factory;
        private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

        public AdminUsersModuleTests(FormApiFactory baseFactory)
        {
            _factory = baseFactory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:AuthPermitLimit", "200"));
        }

        public void Dispose() => _factory.Dispose();

        private async Task<(AdminUser Admin, string Token)> SeedAdminAsync(bool isActive = true)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var tag = Guid.NewGuid().ToString("N")[..8];
            var admin = new AdminUser
            {
                Username = $"adm_{tag}",
                Email = $"adm_{tag}@safari.ae",
                FullName = $"Admin {tag}",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("InitPass#123", 11),
                IsActive = isActive
            };
            db.AdminUsers.Add(admin);
            await db.SaveChangesAsync();

            return (admin, jwt.GenerateAdminToken(admin).Token);
        }

        private async Task<string> SeedSupplierTokenAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var tag = Guid.NewGuid().ToString("N")[..8];
            var supplier = new Supplier
            {
                SupplierCode = $"SUP-AU-{tag}",
                Username = $"sup_au_{tag}",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("SupPass#123", 11),
                IsDefaultPassword = false,
                IsActive = true,
                OverallStatus = OverallStatus.Draft
            };
            db.Suppliers.Add(supplier);
            await db.SaveChangesAsync();

            return jwt.GenerateSupplierToken(supplier).Token;
        }

        [Fact]
        public async Task Create_Valid_StoresBcryptHash_OmitsPasswordFromResponse_LogsAudit_AndAllowsLogin()
        {
            var (actor, token) = await SeedAdminAsync();
            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var userName = $"finance.ops_{Guid.NewGuid():N}"[..18];
            const string chosenPwd = "Strong@Pass99";

            var res = await client.PostAsJsonAsync("/api/admin/users", new
            {
                userName,
                password = chosenPwd,
                fullName = "Finance Reviewer"
            });

            Assert.Equal(HttpStatusCode.Created, res.StatusCode);
            var rawJson = await res.Content.ReadAsStringAsync();
            Assert.DoesNotContain(chosenPwd, rawJson, StringComparison.Ordinal);
            Assert.DoesNotContain("passwordHash", rawJson, StringComparison.OrdinalIgnoreCase);

            var created = JsonSerializer.Deserialize<AdminUserDto>(rawJson, JsonOpts);
            Assert.NotNull(created);
            Assert.Equal(userName, created!.UserName);
            Assert.Equal("Finance Reviewer", created.FullName);
            Assert.True(created.IsActive);

            // Verify DB stores BCrypt hash, never plain password, and writes Created audit entry
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var dbUser = await db.AdminUsers.AsNoTracking().FirstAsync(a => a.AdminUserId == created.Id);
                Assert.NotEqual(chosenPwd, dbUser.PasswordHash);
                Assert.True(
                    dbUser.PasswordHash.StartsWith("$2a$") ||
                    dbUser.PasswordHash.StartsWith("$2b$") ||
                    dbUser.PasswordHash.StartsWith("$2y$"),
                    "Stored PasswordHash must be a BCrypt hash.");
                Assert.True(BCrypt.Net.BCrypt.Verify(chosenPwd, dbUser.PasswordHash));
                Assert.Null(dbUser.Email);

                var audit = await db.AdminUserAuditLogs.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.TargetAdminUserId == created.Id && x.Action == "Created");
                Assert.NotNull(audit);
                Assert.Equal(actor.AdminUserId, audit!.PerformedByAdminUserId);
                Assert.Null(audit.Details);
            }

            // New user can log in through existing admin login endpoint
            var anonClient = _factory.CreateClient();
            var loginRes = await anonClient.PostAsJsonAsync("/api/auth/admin/login", new AdminLoginRequestDto
            {
                UsernameOrEmail = userName,
                Password = chosenPwd
            });
            Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
            var loginBody = await loginRes.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOpts);
            Assert.NotNull(loginBody);
            Assert.False(string.IsNullOrWhiteSpace(loginBody!.Token));
            Assert.Equal(userName, loginBody.Username);

            // Duplicate username (case-insensitive) -> 409 USERNAME_EXISTS
            var dupRes = await client.PostAsJsonAsync("/api/admin/users", new
            {
                userName = userName.ToUpperInvariant(),
                password = "Another@Pass88"
            });
            Assert.Equal(HttpStatusCode.Conflict, dupRes.StatusCode);
            var dupBody = await dupRes.Content.ReadAsStringAsync();
            Assert.Contains("USERNAME_EXISTS", dupBody);
        }

        [Theory]
        [InlineData("abc", "Strong@Pass99", "userName")]            // too short (<4)
        [InlineData("bad name!", "Strong@Pass99", "userName")]      // invalid chars
        [InlineData("validuser1", "Sh0rt!", "password")]            // password < 8
        [InlineData("validuser2", "lowercase1!", "password")]       // missing uppercase
        [InlineData("validuser3", "UPPERCASE1!", "password")]       // missing lowercase
        [InlineData("validuser4", "NoDigitsHere!", "password")]     // missing digit
        [InlineData("validuser5", "NoSymbols123", "password")]      // missing symbol
        [InlineData("Same@Pass1", "Same@Pass1", "password")]        // password equals username
        public async Task Create_InvalidUserNameOrWeakPassword_Returns400WithFieldErrors(
            string userName, string password, string expectedField)
        {
            var (_, token) = await SeedAdminAsync();
            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var res = await client.PostAsJsonAsync("/api/admin/users", new { userName, password });
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.TryGetProperty("errors", out var errorsEl));
            Assert.True(errorsEl.TryGetProperty(expectedField, out var fieldErrs),
                $"Expected validation error for field '{expectedField}'.");
            Assert.True(fieldErrs.GetArrayLength() > 0);
        }

        [Fact]
        public async Task DeactivatedAdmin_CannotLogin_AndExistingTokenIsRejectedImmediately()
        {
            var (_, actorToken) = await SeedAdminAsync();
            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", actorToken);

            var userName = $"deact_{Guid.NewGuid():N}"[..16];
            const string pwd = "Active@Pass123";
            var createRes = await client.PostAsJsonAsync("/api/admin/users", new { userName, password = pwd });
            Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
            var created = (await createRes.Content.ReadFromJsonAsync<AdminUserDto>(JsonOpts))!;

            // Log in as new user and verify token works
            var targetClient = _factory.CreateClient();
            var loginRes = await targetClient.PostAsJsonAsync("/api/auth/admin/login", new AdminLoginRequestDto
            {
                UsernameOrEmail = userName,
                Password = pwd
            });
            Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
            var loginBody = (await loginRes.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOpts))!;
            targetClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody.Token);

            var meBefore = await targetClient.GetAsync("/api/auth/me");
            Assert.Equal(HttpStatusCode.OK, meBefore.StatusCode);

            // Deactivate target user
            var patchRes = await client.PatchAsJsonAsync($"/api/admin/users/{created.Id}/status", new { isActive = false });
            Assert.Equal(HttpStatusCode.OK, patchRes.StatusCode);

            // Existing token must now be rejected (401)
            var meAfter = await targetClient.GetAsync("/api/auth/me");
            Assert.Equal(HttpStatusCode.Unauthorized, meAfter.StatusCode);

            // New login attempt must also fail (401)
            var relogin = await _factory.CreateClient().PostAsJsonAsync("/api/auth/admin/login", new AdminLoginRequestDto
            {
                UsernameOrEmail = userName,
                Password = pwd
            });
            Assert.Equal(HttpStatusCode.Unauthorized, relogin.StatusCode);
        }

        [Fact]
        public async Task SafetyRules_CannotDeactivateSelf_CannotResetSelf_AndCannotDeactivateLastActiveAdmin()
        {
            var (actor, actorToken) = await SeedAdminAsync();
            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", actorToken);

            // Cannot deactivate self -> 400 CANNOT_DEACTIVATE_SELF
            var selfDeact = await client.PatchAsJsonAsync($"/api/admin/users/{actor.AdminUserId}/status", new { isActive = false });
            Assert.Equal(HttpStatusCode.BadRequest, selfDeact.StatusCode);
            Assert.Contains("CANNOT_DEACTIVATE_SELF", await selfDeact.Content.ReadAsStringAsync());

            // Cannot reset own password via reset-password -> 400 USE_CHANGE_PASSWORD
            var selfReset = await client.PostAsJsonAsync($"/api/admin/users/{actor.AdminUserId}/reset-password", new { newPassword = "New@Password99" });
            Assert.Equal(HttpStatusCode.BadRequest, selfReset.StatusCode);
            Assert.Contains("USE_CHANGE_PASSWORD", await selfReset.Content.ReadAsStringAsync());

            // Isolated in-memory DB test for LAST_ADMIN (when only 1 active admin exists)
            var opts = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"LastAdmin_{Guid.NewGuid()}")
                .Options;
            using var isolatedDb = new AppDbContext(opts);
            var onlyActive = new AdminUser { Username = "only_active", PasswordHash = "x", FullName = "Only", IsActive = true };
            var inactiveOther = new AdminUser { Username = "inactive_other", PasswordHash = "x", FullName = "Other", IsActive = false };
            isolatedDb.AdminUsers.AddRange(onlyActive, inactiveOther);
            await isolatedDb.SaveChangesAsync();

            var svc = new KYC_eInvoiceHub.Business.Services.Admin.AdminUserService(
                isolatedDb,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<KYC_eInvoiceHub.Business.Services.Admin.AdminUserService>.Instance);

            var ex = await Assert.ThrowsAsync<AdminUserOperationException>(() =>
                svc.SetStatusAsync(onlyActive.AdminUserId, isActive: false, performedByAdminId: inactiveOther.AdminUserId));
            Assert.Equal(400, ex.StatusCode);
            Assert.Equal("LAST_ADMIN", ex.ErrorCode);
        }

        [Fact]
        public async Task ResetPassword_InvalidatesOldPassword_AndAllowsNewPassword()
        {
            var (_, actorToken) = await SeedAdminAsync();
            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", actorToken);

            var userName = $"rst_{Guid.NewGuid():N}"[..16];
            const string oldPwd = "Old@Password1";
            const string newPwd = "New@Password2";

            var createRes = await client.PostAsJsonAsync("/api/admin/users", new { userName, password = oldPwd });
            var created = (await createRes.Content.ReadFromJsonAsync<AdminUserDto>(JsonOpts))!;

            var resetRes = await client.PostAsJsonAsync($"/api/admin/users/{created.Id}/reset-password", new { newPassword = newPwd });
            Assert.Equal(HttpStatusCode.NoContent, resetRes.StatusCode);

            var anon = _factory.CreateClient();
            var oldLogin = await anon.PostAsJsonAsync("/api/auth/admin/login", new AdminLoginRequestDto { UsernameOrEmail = userName, Password = oldPwd });
            Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

            var newLogin = await anon.PostAsJsonAsync("/api/auth/admin/login", new AdminLoginRequestDto { UsernameOrEmail = userName, Password = newPwd });
            Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
        }

        [Fact]
        public async Task List_SupportsSearch_ActiveFilter_Paging_AndNeverContainsPasswordHash()
        {
            var (_, actorToken) = await SeedAdminAsync();
            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", actorToken);

            var uniquePrefix = $"srch{Guid.NewGuid():N}"[..10];
            var u1Res = await client.PostAsJsonAsync("/api/admin/users", new { userName = $"{uniquePrefix}_a", password = "Valid@Pass123", fullName = "Alpha Tester" });
            var u2Res = await client.PostAsJsonAsync("/api/admin/users", new { userName = $"{uniquePrefix}_b", password = "Valid@Pass123", fullName = "Beta Tester" });
            var u2 = (await u2Res.Content.ReadFromJsonAsync<AdminUserDto>(JsonOpts))!;
            await client.PatchAsJsonAsync($"/api/admin/users/{u2.Id}/status", new { isActive = false });
            Assert.Equal(HttpStatusCode.Created, u1Res.StatusCode);

            // Search + active filter
            var activeRes = await client.GetAsync($"/api/admin/users?search={uniquePrefix}&isActive=true&page=1&pageSize=10");
            Assert.Equal(HttpStatusCode.OK, activeRes.StatusCode);
            var raw = await activeRes.Content.ReadAsStringAsync();
            Assert.DoesNotContain("passwordHash", raw, StringComparison.OrdinalIgnoreCase);

            var paged = JsonSerializer.Deserialize<PagedAdminUsersDto>(raw, JsonOpts)!;
            Assert.Equal(1, paged.TotalCount);
            Assert.Single(paged.Items);
            Assert.Equal($"{uniquePrefix}_a", paged.Items[0].UserName);

            // Paging across both
            var page1 = await client.GetFromJsonAsync<PagedAdminUsersDto>($"/api/admin/users?search={uniquePrefix}&page=1&pageSize=1", JsonOpts);
            Assert.NotNull(page1);
            Assert.Equal(2, page1!.TotalCount);
            Assert.Single(page1.Items);
        }

        [Fact]
        public async Task GeneratePassword_ReturnsStrong12CharUnambiguousPassword_WithNoStoreHeader()
        {
            var (_, actorToken) = await SeedAdminAsync();
            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", actorToken);

            var res = await client.GetAsync("/api/admin/users/generate-password");
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            Assert.Contains("no-store", res.Headers.CacheControl?.ToString() ?? string.Empty);

            var dto = await res.Content.ReadFromJsonAsync<GeneratedSecretDto>(JsonOpts);
            Assert.NotNull(dto);
            var pwd = dto!.Value;
            Assert.Equal(12, pwd.Length);
            Assert.Contains(pwd, char.IsUpper);
            Assert.Contains(pwd, char.IsLower);
            Assert.Contains(pwd, char.IsDigit);
            Assert.Contains(pwd, c => !char.IsLetterOrDigit(c));
            foreach (var ambiguous in new[] { '0', 'O', 'o', '1', 'l', 'I' })
            {
                Assert.DoesNotContain(ambiguous, pwd);
            }
        }

        [Fact]
        public async Task Authorization_NoTokenGets401_AndSupplierTokenGets403_OnEveryAdminUsersEndpoint()
        {
            var supplierToken = await SeedSupplierTokenAsync();
            var client = _factory.CreateClient();

            var endpoints = new (HttpMethod Method, string Path, string? JsonBody)[]
            {
                (HttpMethod.Post, "/api/admin/users", "{}"),
                (HttpMethod.Get, "/api/admin/users", null),
                (HttpMethod.Get, "/api/admin/users/1", null),
                (HttpMethod.Put, "/api/admin/users/1", "{}"),
                (HttpMethod.Post, "/api/admin/users/1/reset-password", "{}"),
                (HttpMethod.Patch, "/api/admin/users/1/status", "{}"),
                (HttpMethod.Get, "/api/admin/users/generate-password", null),
            };

            foreach (var (method, path, body) in endpoints)
            {
                using var reqAnon = new HttpRequestMessage(method, path);
                if (body != null) reqAnon.Content = new StringContent(body, Encoding.UTF8, "application/json");
                var anonRes = await client.SendAsync(reqAnon);
                Assert.Equal(HttpStatusCode.Unauthorized, anonRes.StatusCode);

                using var reqSup = new HttpRequestMessage(method, path);
                reqSup.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supplierToken);
                if (body != null) reqSup.Content = new StringContent(body, Encoding.UTF8, "application/json");
                var supRes = await client.SendAsync(reqSup);
                Assert.Equal(HttpStatusCode.Forbidden, supRes.StatusCode);
            }
        }

        [Fact]
        public void ReflectionTest_NoAdminUsersControllerResponseType_ContainsPasswordOrPasswordHash()
        {
            var controllerType = typeof(AdminUsersController);
            var responseTypes = controllerType
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .SelectMany(m => m.GetCustomAttributes<ProducesResponseTypeAttribute>())
                .Select(a => a.Type)
                .Where(t => t != null && t != typeof(void))
                .Distinct()
                .ToList();

            Assert.NotEmpty(responseTypes);

            var visited = new HashSet<Type>();
            void InspectType(Type t)
            {
                if (!visited.Add(t) || t.IsPrimitive || t == typeof(string) || t == typeof(DateTime) || t == typeof(DateTime?))
                    return;

                if (t.IsGenericType)
                {
                    foreach (var arg in t.GetGenericArguments())
                        InspectType(arg);
                }

                foreach (var prop in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    Assert.False(
                        string.Equals(prop.Name, "Password", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(prop.Name, "PasswordHash", StringComparison.OrdinalIgnoreCase),
                        $"Response type '{t.FullName}' must not contain property '{prop.Name}'.");

                    if (prop.PropertyType.Namespace?.StartsWith("KYC_eInvoiceHub", StringComparison.Ordinal) == true ||
                        (prop.PropertyType.IsGenericType && prop.PropertyType.GetGenericArguments().Any(a => a.Namespace?.StartsWith("KYC_eInvoiceHub", StringComparison.Ordinal) == true)))
                    {
                        InspectType(prop.PropertyType);
                    }
                }
            }

            foreach (var rt in responseTypes)
            {
                InspectType(rt);
            }
        }
    }
}
