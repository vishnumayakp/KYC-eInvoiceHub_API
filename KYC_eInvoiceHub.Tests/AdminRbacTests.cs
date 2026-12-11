using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using KYC_eInvoiceHub.API.Authorization;
using KYC_eInvoiceHub.Business.DTOs.AdminUsers;
using KYC_eInvoiceHub.Business.DTOs.Auth;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace KYC_eInvoiceHub.Tests
{
    public class AdminRbacTests : IClassFixture<FormApiFactory>, IDisposable
    {
        private readonly WebApplicationFactory<Program> _factory;
        private readonly HttpClient _client;
        private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

        public AdminRbacTests(FormApiFactory baseFactory)
        {
            _factory = baseFactory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("RateLimiting:AuthPermitLimit", "500");
                builder.UseSetting("RateLimiting:ExportPermitLimit", "500");
            });
            _client = _factory.CreateClient();
        }

        public void Dispose()
        {
            _client.Dispose();
            _factory.Dispose();
        }

        private async Task<(AdminUser User, string Token)> SeedAdminUserAsync(
            string username,
            string password,
            AdminRole role = AdminRole.Admin,
            bool isActive = true)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var entity = new AdminUser
            {
                Username = username,
                Email = null,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 11),
                FullName = $"Test {role} {username}",
                Role = role,
                IsActive = isActive,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            db.AdminUsers.Add(entity);
            await db.SaveChangesAsync();

            var (token, _) = jwt.GenerateAdminToken(entity);
            return (entity, token);
        }

        private async Task<(Supplier Supplier, string Token)> SeedSupplierAsync(
            string code,
            OverallStatus status = OverallStatus.FormSubmitted)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var supplier = new Supplier
            {
                SupplierCode = code,
                Username = $"user_{code}",
                Email = $"{code}@example.ae",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Supplier#1234", workFactor: 11),
                IsDefaultPassword = false,
                IsActive = true,
                OverallStatus = status,
                SubmittedAt = status == OverallStatus.Draft ? null : DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            db.Suppliers.Add(supplier);
            await db.SaveChangesAsync();

            var (token, _) = jwt.GenerateSupplierToken(supplier);
            return (supplier, token);
        }

        private static HttpRequestMessage BuildRequest(string method, string routeTemplate, int supplierId, int adminId, string? bearerToken)
        {
            var url = "/" + routeTemplate
                .Replace("{supplierId:int}", supplierId.ToString())
                .Replace("{documentId:int}", "1")
                .Replace("{version:int}", "1")
                .Replace("{id:int}", routeTemplate.Contains("users") ? adminId.ToString() : supplierId.ToString());

            var req = new HttpRequestMessage(new HttpMethod(method), url);
            if (!string.IsNullOrEmpty(bearerToken))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
            }

            if (method is "POST" or "PUT" or "PATCH")
            {
                if (url.Contains("import-excel", StringComparison.OrdinalIgnoreCase))
                {
                    var multipart = new MultipartFormDataContent();
                    multipart.Add(new ByteArrayContent(Array.Empty<byte>()), "file", "empty.xlsx");
                    req.Content = multipart;
                }
                else
                {
                    req.Content = new StringContent("{}", Encoding.UTF8, "application/json");
                }
            }

            return req;
        }

        [Fact]
        public void AdminEndpointMatrix_CoversEveryDiscoveredAdminEndpoint()
        {
            using var scope = _factory.Services.CreateScope();
            var dataSource = scope.ServiceProvider.GetRequiredService<EndpointDataSource>();

            var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var endpoint in dataSource.Endpoints.OfType<RouteEndpoint>())
            {
                var pattern = endpoint.RoutePattern.RawText?.TrimStart('/');
                if (string.IsNullOrEmpty(pattern) || !pattern.StartsWith("api/admin/", StringComparison.OrdinalIgnoreCase))
                    continue;

                var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? Array.Empty<string>();
                foreach (var method in methods)
                {
                    discovered.Add($"{method} {pattern}");
                }
            }

            Assert.NotEmpty(discovered);

            var missingFromMatrix = discovered
                .Where(e => !Policies.AdminEndpointMatrix.ContainsKey(e))
                .ToList();

            Assert.True(
                missingFromMatrix.Count == 0,
                $"Admin endpoints missing from Policies.AdminEndpointMatrix: {string.Join(", ", missingFromMatrix)}");

            var staleInMatrix = Policies.AdminEndpointMatrix.Keys
                .Where(k => !discovered.Contains(k))
                .ToList();

            Assert.True(
                staleInMatrix.Count == 0,
                $"Stale entries in Policies.AdminEndpointMatrix not found in router: {string.Join(", ", staleInMatrix)}");
        }

        [Fact]
        public async Task AdminEndpointMatrix_EnforcesAuthForAllFourCallersAcrossEveryAdminEndpoint()
        {
            var (admin, adminToken) = await SeedAdminUserAsync($"rbac_adm_{Guid.NewGuid():N}"[..18], "Admin#Pass123", AdminRole.Admin);
            var (_, userToken) = await SeedAdminUserAsync($"rbac_usr_{Guid.NewGuid():N}"[..18], "User#Pass123", AdminRole.User);
            var (supplier, supplierToken) = await SeedSupplierAsync($"RBAC_{Guid.NewGuid():N}"[..12], OverallStatus.Draft);

            foreach (var (endpointKey, requiredPolicy) in Policies.AdminEndpointMatrix)
            {
                var parts = endpointKey.Split(' ', 2);
                var method = parts[0];
                var route = parts[1];

                // 1. Anonymous -> 401
                using (var anonResp = await _client.SendAsync(BuildRequest(method, route, supplier.SupplierId, admin.AdminUserId, null)))
                {
                    Assert.True(
                        anonResp.StatusCode == HttpStatusCode.Unauthorized,
                        $"Anonymous on [{endpointKey}] expected 401 but got {(int)anonResp.StatusCode}");
                }

                // 2. Supplier -> 403 INSUFFICIENT_ROLE
                using (var supResp = await _client.SendAsync(BuildRequest(method, route, supplier.SupplierId, admin.AdminUserId, supplierToken)))
                {
                    Assert.True(
                        supResp.StatusCode == HttpStatusCode.Forbidden,
                        $"Supplier on [{endpointKey}] expected 403 but got {(int)supResp.StatusCode}");
                    var supBody = await supResp.Content.ReadAsStringAsync();
                    Assert.Contains("INSUFFICIENT_ROLE", supBody);
                }

                // 3. User (view-only) -> allowed for AdminPortalAccess, 403 INSUFFICIENT_ROLE for AdminOnly
                using (var userResp = await _client.SendAsync(BuildRequest(method, route, supplier.SupplierId, admin.AdminUserId, userToken)))
                {
                    if (requiredPolicy == Policies.AdminOnly)
                    {
                        Assert.True(
                            userResp.StatusCode == HttpStatusCode.Forbidden,
                            $"User on AdminOnly [{endpointKey}] expected 403 but got {(int)userResp.StatusCode}");
                        var userBody = await userResp.Content.ReadAsStringAsync();
                        Assert.Contains("INSUFFICIENT_ROLE", userBody);
                    }
                    else
                    {
                        Assert.True(
                            userResp.StatusCode != HttpStatusCode.Unauthorized &&
                            userResp.StatusCode != HttpStatusCode.Forbidden,
                            $"User on AdminPortalAccess [{endpointKey}] should be authorized but got {(int)userResp.StatusCode}");
                    }
                }

                // 4. Admin -> never 401 or 403 (authorization succeeds; domain 400/404/409 is fine for synthetic payload)
                using (var adminResp = await _client.SendAsync(BuildRequest(method, route, supplier.SupplierId, admin.AdminUserId, adminToken)))
                {
                    Assert.True(
                        adminResp.StatusCode != HttpStatusCode.Unauthorized &&
                        adminResp.StatusCode != HttpStatusCode.Forbidden,
                        $"Admin on [{endpointKey}] should pass authorization but got {(int)adminResp.StatusCode}");
                }
            }
        }

        [Fact]
        public async Task UserRole_CanManageReviewQueueAndReadDashboardAndSuppliers_AndCannotManageSuppliersOrUsers()
        {
            var (_, userToken) = await SeedAdminUserAsync($"usr_ok_{Guid.NewGuid():N}"[..18], "User#Pass123", AdminRole.User);
            var (supplier, _) = await SeedSupplierAsync($"SUB_{Guid.NewGuid():N}"[..12], OverallStatus.FormSubmitted);

            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userToken);

            // Allowed endpoints: dashboard, suppliers read, review queue, full dossier
            var dashResp = await _client.GetAsync("/api/admin/verifications/dashboard-stats");
            Assert.Equal(HttpStatusCode.OK, dashResp.StatusCode);

            var listResp = await _client.GetAsync("/api/admin/suppliers?page=1&pageSize=10");
            Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);

            var detailResp = await _client.GetAsync($"/api/admin/suppliers/{supplier.SupplierId}");
            Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);

            var templateResp = await _client.GetAsync("/api/admin/suppliers/import-template");
            Assert.Equal(HttpStatusCode.OK, templateResp.StatusCode);

            var queueResp = await _client.GetAsync("/api/admin/verifications/submitted");
            Assert.Equal(HttpStatusCode.OK, queueResp.StatusCode);

            var dossierResp = await _client.GetAsync($"/api/admin/verifications/{supplier.SupplierId}/full-dossier");
            Assert.Equal(HttpStatusCode.OK, dossierResp.StatusCode);

            // User can create suppliers (validation 400 on empty body proves authorization passed, not 403)
            var createSupResp = await _client.PostAsJsonAsync("/api/admin/suppliers", new { });
            Assert.NotEqual(HttpStatusCode.Unauthorized, createSupResp.StatusCode);
            Assert.NotEqual(HttpStatusCode.Forbidden, createSupResp.StatusCode);

            // AdminOnly endpoints: supplier status update & user management must return 403 INSUFFICIENT_ROLE
            var statusSupResp = await _client.PatchAsJsonAsync($"/api/admin/suppliers/{supplier.SupplierId}/status", new { isActive = false });
            Assert.Equal(HttpStatusCode.Forbidden, statusSupResp.StatusCode);
            Assert.Contains("INSUFFICIENT_ROLE", await statusSupResp.Content.ReadAsStringAsync());

            var usersResp = await _client.GetAsync("/api/admin/users");
            Assert.Equal(HttpStatusCode.Forbidden, usersResp.StatusCode);
            Assert.Contains("INSUFFICIENT_ROLE", await usersResp.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task TokenRevalidation_RejectsDemotedOrDeactivatedAdminImmediately_WithSessionOutdated()
        {
            var (primaryAdmin, primaryToken) = await SeedAdminUserAsync($"prim_{Guid.NewGuid():N}"[..18], "Admin#Pass123", AdminRole.Admin);
            var (targetAdmin, targetToken) = await SeedAdminUserAsync($"targ_{Guid.NewGuid():N}"[..18], "Admin#Pass123", AdminRole.Admin);

            // Confirm targetAdmin's token works initially
            using (var initialReq = new HttpRequestMessage(HttpMethod.Get, "/api/admin/users"))
            {
                initialReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", targetToken);
                var initialResp = await _client.SendAsync(initialReq);
                Assert.Equal(HttpStatusCode.OK, initialResp.StatusCode);
            }

            // Primary admin demotes targetAdmin from Admin -> User
            using (var demoteReq = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{targetAdmin.AdminUserId}"))
            {
                demoteReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", primaryToken);
                demoteReq.Content = JsonContent.Create(new UpdateAdminUserRequestDto
                {
                    FullName = targetAdmin.FullName,
                    IsActive = true,
                    Role = "User"
                });
                var demoteResp = await _client.SendAsync(demoteReq);
                Assert.Equal(HttpStatusCode.OK, demoteResp.StatusCode);
            }

            // Target's OLD Admin token is immediately rejected with 401 SESSION_OUTDATED
            using (var staleReq = new HttpRequestMessage(HttpMethod.Get, "/api/admin/verifications/dashboard-stats"))
            {
                staleReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", targetToken);
                var staleResp = await _client.SendAsync(staleReq);
                Assert.Equal(HttpStatusCode.Unauthorized, staleResp.StatusCode);
                var staleBody = await staleResp.Content.ReadAsStringAsync();
                Assert.Contains("SESSION_OUTDATED", staleBody);
            }

            // Target logs in fresh -> gets User token -> works on dashboard
            var loginResp = await _client.PostAsJsonAsync("/api/auth/admin/login", new AdminLoginRequestDto
            {
                UsernameOrEmail = targetAdmin.Username,
                Password = "Admin#Pass123"
            });
            Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
            var loginPayload = await loginResp.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOpts);
            Assert.NotNull(loginPayload);
            Assert.Equal("User", loginPayload!.Role);

            // Now deactivate target -> fresh Viewer token is immediately rejected with 401 SESSION_OUTDATED
            using (var deactReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/admin/users/{targetAdmin.AdminUserId}/status"))
            {
                deactReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", primaryToken);
                deactReq.Content = JsonContent.Create(new UpdateAdminStatusRequestDto { IsActive = false });
                var deactResp = await _client.SendAsync(deactReq);
                Assert.Equal(HttpStatusCode.OK, deactResp.StatusCode);
            }

            using (var deactCheckReq = new HttpRequestMessage(HttpMethod.Get, "/api/admin/verifications/dashboard-stats"))
            {
                deactCheckReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginPayload.Token);
                var deactCheckResp = await _client.SendAsync(deactCheckReq);
                Assert.Equal(HttpStatusCode.Unauthorized, deactCheckResp.StatusCode);
                var body = await deactCheckResp.Content.ReadAsStringAsync();
                Assert.Contains("SESSION_OUTDATED", body);
            }
        }

        [Fact]
        public async Task RoleSafety_PreventsSelfRoleChange_AndProtectsLastActiveAdmin_AndAuditsRoleChanges()
        {
            var (admin1, admin1Token) = await SeedAdminUserAsync($"safe1_{Guid.NewGuid():N}"[..18], "Admin#Pass123", AdminRole.Admin);

            // Make sure admin1 is the ONLY active Admin in this test DB (deactivate other active Admins if any)
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var others = await db.AdminUsers
                    .Where(a => a.AdminUserId != admin1.AdminUserId && a.IsActive && a.Role == AdminRole.Admin)
                    .ToListAsync();
                foreach (var o in others) o.IsActive = false;
                await db.SaveChangesAsync();
            }

            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin1Token);

            // 1. Create user without specifying role -> defaults to User
            var createDefaultResp = await _client.PostAsJsonAsync("/api/admin/users", new CreateAdminUserRequestDto
            {
                UserName = $"defu_{Guid.NewGuid():N}"[..14],
                Password = "Valid#Password9",
                FullName = "Default User"
            });
            Assert.Equal(HttpStatusCode.Created, createDefaultResp.StatusCode);
            var createdUser = await createDefaultResp.Content.ReadFromJsonAsync<AdminUserDto>(JsonOpts);
            Assert.NotNull(createdUser);
            Assert.Equal("User", createdUser!.Role);

            // 2. Admin cannot change their own role -> 400 CANNOT_CHANGE_OWN_ROLE
            var selfRoleResp = await _client.PutAsJsonAsync($"/api/admin/users/{admin1.AdminUserId}", new UpdateAdminUserRequestDto
            {
                FullName = admin1.FullName,
                IsActive = true,
                Role = "User"
            });
            Assert.Equal(HttpStatusCode.BadRequest, selfRoleResp.StatusCode);
            Assert.Contains("CANNOT_CHANGE_OWN_ROLE", await selfRoleResp.Content.ReadAsStringAsync());

            // 3. Even with an active User present, admin1 cannot be demoted by another service call when last active Admin
            using (var scope = _factory.Services.CreateScope())
            {
                var svc = scope.ServiceProvider.GetRequiredService<IAdminUserService>();
                var demoteEx = await Assert.ThrowsAsync<AdminUserOperationException>(() =>
                    svc.UpdateAsync(admin1.AdminUserId, new UpdateAdminUserRequestDto
                    {
                        FullName = admin1.FullName,
                        IsActive = true,
                        Role = "User"
                    }, performedByAdminId: createdUser.Id));
                Assert.Equal(400, demoteEx.StatusCode);
                Assert.Equal("LAST_ADMIN", demoteEx.ErrorCode);

                var deactEx = await Assert.ThrowsAsync<AdminUserOperationException>(() =>
                    svc.SetStatusAsync(admin1.AdminUserId, isActive: false, performedByAdminId: createdUser.Id));
                Assert.Equal(400, deactEx.StatusCode);
                Assert.Equal("LAST_ADMIN", deactEx.ErrorCode);
            }

            // 4. Promote createdUser -> Admin, then demote back -> User (allowed because admin1 is active Admin)
            var promoteResp = await _client.PutAsJsonAsync($"/api/admin/users/{createdUser.Id}", new UpdateAdminUserRequestDto
            {
                FullName = "Promoted Admin",
                IsActive = true,
                Role = "Admin"
            });
            Assert.Equal(HttpStatusCode.OK, promoteResp.StatusCode);
            var promoted = await promoteResp.Content.ReadFromJsonAsync<AdminUserDto>(JsonOpts);
            Assert.Equal("Admin", promoted!.Role);

            var demoteBackResp = await _client.PutAsJsonAsync($"/api/admin/users/{createdUser.Id}", new UpdateAdminUserRequestDto
            {
                FullName = "Demoted User",
                IsActive = true,
                Role = "User"
            });
            Assert.Equal(HttpStatusCode.OK, demoteBackResp.StatusCode);
            var demoted = await demoteBackResp.Content.ReadFromJsonAsync<AdminUserDto>(JsonOpts);
            Assert.Equal("User", demoted!.Role);

            // Verify RoleChanged audit rows exist
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var audits = await db.AdminUserAuditLogs
                    .AsNoTracking()
                    .Where(l => l.TargetAdminUserId == createdUser.Id && l.Action == "RoleChanged")
                    .OrderBy(l => l.Id)
                    .ToListAsync();
                Assert.Equal(2, audits.Count);
                Assert.Contains("User to Admin", audits[0].Details);
                Assert.Contains("Admin to User", audits[1].Details);
            }
        }

        [Fact]
        public async Task ExistingAdminRowDefaultsToAdmin_AndLoginAndMeReturnRoleWithoutPasswordHash()
        {
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var legacyAdmin = new AdminUser
                {
                    Username = $"legacy_{Guid.NewGuid():N}"[..16],
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Legacy#Pass123", workFactor: 11),
                    FullName = "Legacy First Admin",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                db.AdminUsers.Add(legacyAdmin);
                await db.SaveChangesAsync();

                var persisted = await db.AdminUsers.AsNoTracking().FirstAsync(a => a.AdminUserId == legacyAdmin.AdminUserId);
                Assert.Equal(AdminRole.Admin, persisted.Role);

                var loginResp = await _client.PostAsJsonAsync("/api/auth/admin/login", new AdminLoginRequestDto
                {
                    UsernameOrEmail = legacyAdmin.Username,
                    Password = "Legacy#Pass123"
                });
                Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
                var loginRaw = await loginResp.Content.ReadAsStringAsync();
                Assert.DoesNotContain("passwordHash", loginRaw, StringComparison.OrdinalIgnoreCase);

                var loginDto = JsonSerializer.Deserialize<AuthResponseDto>(loginRaw, JsonOpts);
                Assert.NotNull(loginDto);
                Assert.Equal("Admin", loginDto!.Role);

                using var meReq = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
                meReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginDto.Token);
                var meResp = await _client.SendAsync(meReq);
                Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
                var meRaw = await meResp.Content.ReadAsStringAsync();
                Assert.DoesNotContain("passwordHash", meRaw, StringComparison.OrdinalIgnoreCase);
                using var meDoc = JsonDocument.Parse(meRaw);
                Assert.Equal("Admin", meDoc.RootElement.GetProperty("role").GetString());
            }
        }
    }
}
