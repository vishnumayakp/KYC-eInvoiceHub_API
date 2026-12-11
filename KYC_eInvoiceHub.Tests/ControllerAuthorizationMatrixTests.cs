using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using KYC_eInvoiceHub.API.Controllers;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KYC_eInvoiceHub.Tests
{
    public class ControllerAuthorizationMatrixTests : IClassFixture<FormApiFactory>
    {
        private readonly FormApiFactory _factory;

        public ControllerAuthorizationMatrixTests(FormApiFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task EveryApiControllerEndpoint_DiscoveredByReflection_EnforcesAuthorizationMatrix()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var admin = new AdminUser
            {
                Username = $"mat_adm_{Guid.NewGuid():N}"[..16],
                Email = $"madm_{Guid.NewGuid():N}"[..10] + "@safari.ae",
                PasswordHash = "x",
                IsActive = true
            };
            var draftSupplier = new Supplier
            {
                SupplierCode = $"MAT-D-{Guid.NewGuid():N}"[..12],
                Username = $"mat_sup_{Guid.NewGuid():N}"[..16],
                PasswordHash = "x",
                IsDefaultPassword = false,
                IsActive = true,
                OverallStatus = OverallStatus.Draft
            };
            var reviewSupplier = new Supplier
            {
                SupplierCode = $"MAT-R-{Guid.NewGuid():N}"[..12],
                Username = $"mat_rev_{Guid.NewGuid():N}"[..16],
                PasswordHash = "x",
                IsDefaultPassword = false,
                IsActive = true,
                OverallStatus = OverallStatus.UnderAdminReview
            };
            var defaultPwdSupplier = new Supplier
            {
                SupplierCode = $"MAT-P-{Guid.NewGuid():N}"[..12],
                Username = $"mat_pwd_{Guid.NewGuid():N}"[..16],
                PasswordHash = "x",
                IsDefaultPassword = true,
                IsActive = true,
                OverallStatus = OverallStatus.Draft
            };
            db.AdminUsers.Add(admin);
            db.Suppliers.AddRange(draftSupplier, reviewSupplier, defaultPwdSupplier);
            await db.SaveChangesAsync();

            var adminToken = jwt.GenerateAdminToken(admin).Token;
            var supplierToken = jwt.GenerateSupplierToken(draftSupplier).Token;
            var restrictedSupplierToken = jwt.GenerateSupplierToken(defaultPwdSupplier).Token;

            // Dynamically discover EVERY concrete [ApiController] in the API assembly
            var apiAssembly = typeof(AdminVerificationsController).Assembly;
            var controllers = apiAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t)
                            && t.GetCustomAttribute<ApiControllerAttribute>() != null)
                .OrderBy(t => t.Name)
                .ToList();

            Assert.DoesNotContain(controllers, c => c.Name == "EmployeesController");

            var routesChecked = 0;
            var discoveredRoutes = new List<string>();
            var client = _factory.CreateClient();

            foreach (var controller in controllers)
            {
                var rawPrefix = controller.GetCustomAttribute<RouteAttribute>()?.Template ?? string.Empty;
                var controllerToken = controller.Name.EndsWith("Controller", StringComparison.Ordinal)
                    ? controller.Name[..^"Controller".Length]
                    : controller.Name;
                var routePrefix = rawPrefix.Replace("[controller]", controllerToken, StringComparison.OrdinalIgnoreCase);
                var ctrlAuth = controller.GetCustomAttribute<AuthorizeAttribute>(inherit: true);
                var ctrlAllowAnon = controller.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) != null;

                var methods = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

                foreach (var method in methods)
                {
                    var actionAllowAnon = method.GetCustomAttribute<AllowAnonymousAttribute>() != null;
                    if (ctrlAllowAnon || actionAllowAnon) continue;

                    var actionAuth = method.GetCustomAttribute<AuthorizeAttribute>();
                    var effectiveAuth = actionAuth ?? ctrlAuth;
                    Assert.True(effectiveAuth != null,
                        $"Endpoint {controller.Name}.{method.Name} lacks an explicit [Authorize] or [AllowAnonymous] attribute.");

                    var httpAttr = method.GetCustomAttributes<HttpMethodAttribute>().First();
                    var verb = new HttpMethod(httpAttr.HttpMethods.First());
                    var template = string.IsNullOrWhiteSpace(httpAttr.Template)
                        ? routePrefix
                        : httpAttr.Template.StartsWith('/')
                            ? httpAttr.Template.TrimStart('/')
                            : $"{routePrefix.TrimEnd('/')}/{httpAttr.Template.TrimStart('/')}";

                    var roles = effectiveAuth!.Roles ?? string.Empty;
                    var policy = effectiveAuth.Policy ?? string.Empty;
                    var isAdminOnly = (roles.Contains("Admin", StringComparison.OrdinalIgnoreCase) ||
                                       policy.Equals("AdminOnly", StringComparison.OrdinalIgnoreCase) ||
                                       policy.Equals("AdminPortalAccess", StringComparison.OrdinalIgnoreCase)) &&
                                      !roles.Contains("Supplier", StringComparison.OrdinalIgnoreCase);
                    var isSupplierOnly = roles.Contains("Supplier", StringComparison.OrdinalIgnoreCase) &&
                                         !roles.Contains("Admin", StringComparison.OrdinalIgnoreCase);

                    var targetId = isAdminOnly ? reviewSupplier.SupplierId : draftSupplier.SupplierId;
                    var concreteUrl = "/" + template
                        .Replace("{supplierId:int}", targetId.ToString())
                        .Replace("{documentId:int}", "999")
                        .Replace("{id:int}", targetId.ToString())
                        .Replace("{version:int}", "1")
                        .Replace("{id}", "999");

                    var usesForm = method.GetParameters().Any(p =>
                        p.ParameterType == typeof(IFormFile) ||
                        p.GetCustomAttribute<FromFormAttribute>() != null);

                    // 1) No token -> 401 Unauthorized
                    using (var reqNoAuth = BuildRequest(verb, concreteUrl, null, usesForm))
                    {
                        var res = await client.SendAsync(reqNoAuth);
                        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
                    }

                    // 2) Wrong role -> 403 Forbidden (for role-scoped endpoints)
                    if (isAdminOnly)
                    {
                        using var reqWrong = BuildRequest(verb, concreteUrl, supplierToken, usesForm);
                        var res = await client.SendAsync(reqWrong);
                        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
                    }
                    else if (isSupplierOnly)
                    {
                        using var reqWrong = BuildRequest(verb, concreteUrl, adminToken, usesForm);
                        var res = await client.SendAsync(reqWrong);
                        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
                    }

                    // 3) Correct role -> NOT 401 and NOT 403
                    var rightToken = isAdminOnly
                        ? adminToken
                        : template.Contains("change-default-password", StringComparison.OrdinalIgnoreCase)
                            ? restrictedSupplierToken
                            : supplierToken;

                    using (var reqRight = BuildRequest(verb, concreteUrl, rightToken, usesForm))
                    {
                        var res = await client.SendAsync(reqRight);
                        Assert.NotEqual(HttpStatusCode.Unauthorized, res.StatusCode);
                        Assert.NotEqual(HttpStatusCode.Forbidden, res.StatusCode);
                    }

                    discoveredRoutes.Add($"{verb.Method} {template}");
                    routesChecked++;
                }
            }

            Assert.Contains(discoveredRoutes, r => r.Equals("GET api/supplier/export/excel", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(discoveredRoutes, r => r.Equals("GET api/admin/verifications/{supplierId:int}/export/excel", StringComparison.OrdinalIgnoreCase));
            Assert.True(routesChecked >= 41, $"Expected at least 41 protected endpoints across all controllers, checked {routesChecked}.");

            // Default-password supplier must receive 403 Forbidden on supplier export endpoint
            using (var reqRestricted = BuildRequest(HttpMethod.Get, "/api/supplier/export/excel", restrictedSupplierToken, usesForm: false))
            {
                var res = await client.SendAsync(reqRestricted);
                Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
            }
        }

        [Fact]
        public async Task DataIsolation_SupplierACannotReadWriteUploadDownloadOrSubmitSupplierB()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var supplierA = new Supplier
            {
                SupplierCode = $"ISO-A-{Guid.NewGuid():N}"[..12],
                Username = $"iso_a_{Guid.NewGuid():N}"[..16],
                PasswordHash = "x",
                IsDefaultPassword = false,
                IsActive = true,
                OverallStatus = OverallStatus.Draft
            };
            var supplierB = new Supplier
            {
                SupplierCode = $"ISO-B-{Guid.NewGuid():N}"[..12],
                Username = $"iso_b_{Guid.NewGuid():N}"[..16],
                PasswordHash = "x",
                IsDefaultPassword = false,
                IsActive = true,
                OverallStatus = OverallStatus.Draft
            };
            db.Suppliers.AddRange(supplierA, supplierB);
            await db.SaveChangesAsync();

            // Seed Supplier B header + document
            db.SupplierHeaderInformation.Add(new SupplierHeaderInformation
            {
                SupplierId = supplierB.SupplierId,
                SupplierName = "Secret Supplier B LLC",
                RecipientCustomer = "Safari Hypermarket LLC"
            });
            var docB = new SupplierDocument
            {
                SupplierId = supplierB.SupplierId,
                DocumentTypeCode = "TRADE_LICENCE",
                DocumentName = "Valid Trade Licence",
                RequirementStatus = RequirementStatus.Required,
                FileName = "secret_b.pdf",
                StoredFilePath = "isolation/secret_b.pdf",
                ContentType = "application/pdf",
                FileSizeBytes = 128,
                UploadStatus = UploadStatus.Uploaded,
                UploadedAt = DateTime.UtcNow
            };
            db.SupplierDocuments.Add(docB);
            await db.SaveChangesAsync();

            var clientA = _factory.CreateClient();
            clientA.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", jwt.GenerateSupplierToken(supplierA).Token);

            // 1) Reading form with Supplier B's ID in query string still returns Supplier A only
            var formRes = await clientA.GetAsync($"/api/supplier/form?supplierId={supplierB.SupplierId}");
            Assert.Equal(HttpStatusCode.OK, formRes.StatusCode);
            var formBody = await formRes.Content.ReadAsStringAsync();
            Assert.Contains(supplierA.SupplierCode, formBody);
            Assert.DoesNotContain("Secret Supplier B LLC", formBody);

            // 2) Writing Header with Supplier B's ID in query string writes only to Supplier A, never touching Supplier B
            var saveRes = await clientA.PutAsJsonAsync($"/api/supplier/form/header?supplierId={supplierB.SupplierId}", new
            {
                supplierName = "Supplier A Own Name",
                recipientCustomer = "Safari Hypermarket LLC"
            });
            Assert.Equal(HttpStatusCode.OK, saveRes.StatusCode);

            using (var verifyScope = _factory.Services.CreateScope())
            {
                var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var bHeader = await verifyDb.SupplierHeaderInformation.AsNoTracking()
                    .FirstAsync(h => h.SupplierId == supplierB.SupplierId);
                Assert.Equal("Secret Supplier B LLC", bHeader.SupplierName);
            }

            // 3) Downloading Supplier B's document returns 404 (not leaked)
            var dlRes = await clientA.GetAsync($"/api/supplier/form/section-g/{docB.Id}/download");
            Assert.Equal(HttpStatusCode.NotFound, dlRes.StatusCode);

            // 4) Deleting Supplier B's document returns 404 and leaves docB intact
            var delRes = await clientA.DeleteAsync($"/api/supplier/form/section-g/{docB.Id}");
            Assert.Equal(HttpStatusCode.NotFound, delRes.StatusCode);

            // 5) Submitting with Supplier B's ID in query string validates Supplier A (not B) and never changes Supplier B's status
            var subRes = await clientA.PostAsync($"/api/supplier/form/submit?supplierId={supplierB.SupplierId}", null);
            Assert.Equal(HttpStatusCode.BadRequest, subRes.StatusCode);
            using (var verifyScope2 = _factory.Services.CreateScope())
            {
                var verifyDb = verifyScope2.ServiceProvider.GetRequiredService<AppDbContext>();
                var bSup = await verifyDb.Suppliers.AsNoTracking().FirstAsync(s => s.SupplierId == supplierB.SupplierId);
                Assert.Equal(OverallStatus.Draft, bSup.OverallStatus);
            }
        }

        private static HttpRequestMessage BuildRequest(HttpMethod verb, string url, string? token, bool usesForm)
        {
            var req = new HttpRequestMessage(verb, url);
            if (!string.IsNullOrEmpty(token))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            if (verb == HttpMethod.Post || verb == HttpMethod.Put || verb == HttpMethod.Patch)
            {
                req.Content = usesForm
                    ? new MultipartFormDataContent()
                    : new StringContent("{}", Encoding.UTF8, "application/json");
            }
            return req;
        }
    }
}
