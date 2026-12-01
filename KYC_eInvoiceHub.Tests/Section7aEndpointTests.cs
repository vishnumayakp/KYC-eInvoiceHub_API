using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KYC_eInvoiceHub.Tests
{
    public class Section7aEndpointTests : IClassFixture<FormApiFactory>
    {
        private readonly FormApiFactory _factory;

        public Section7aEndpointTests(FormApiFactory factory) => _factory = factory;

        private async Task<Supplier> SeedSupplier(string code, OverallStatus status = OverallStatus.Draft, bool pwdChanged = true)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var s = new Supplier
            {
                SupplierCode = code + "-" + Guid.NewGuid().ToString("N")[..6],
                Username = code + " user",
                Email = code.ToLower() + "@example.com",
                PasswordHash = "hash",
                IsDefaultPassword = !pwdChanged,
                OverallStatus = status
            };
            foreach (var c in new[] { "HEADER", "A1", "A2", "A3", "B", "C", "D", "E", "F", "G", "H" })
            {
                s.SectionStatuses.Add(new SupplierSectionStatus { SectionCode = c, Status = SectionStatus.NotStarted });
            }
            db.Suppliers.Add(s);
            await db.SaveChangesAsync();
            return s;
        }

        private string TokenFor(Supplier s)
        {
            using var scope = _factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<IJwtTokenService>().GenerateSupplierToken(s).Token;
        }

        private HttpClient CreateClient(string? token = null)
        {
            var client = _factory.CreateClient();
            if (token != null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        // ─── Header Tests ────────────────────────────────────────────────────────

        [Fact]
        public async Task Header_SaveAndReload_ReturnsSavedData_AndCompletesStatus()
        {
            var supplier = await SeedSupplier("HD1");
            var token = TokenFor(supplier);
            var client = CreateClient(token);

            var dto = new HeaderSectionDto
            {
                SupplierName = "Al Falah Trading LLC",
                SupplierReferenceCode = "VEND-999"
            };

            var putRes = await client.PutAsJsonAsync("/api/supplier/form/header", dto);
            Assert.Equal(HttpStatusCode.OK, putRes.StatusCode);
            var putData = await putRes.Content.ReadFromJsonAsync<HeaderSectionDto>();
            Assert.NotNull(putData);
            Assert.Equal("Al Falah Trading LLC", putData.SupplierName);
            Assert.Equal("Safari Hypermarket LLC", putData.RecipientCustomer);

            var getRes = await client.GetAsync("/api/supplier/form/header");
            Assert.Equal(HttpStatusCode.OK, getRes.StatusCode);
            var getData = await getRes.Content.ReadFromJsonAsync<HeaderSectionDto>();
            Assert.NotNull(getData);
            Assert.Equal("Al Falah Trading LLC", getData.SupplierName);

            // Verify SectionStatus is Completed and history entry written
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var status = await db.SupplierSectionStatuses.FirstOrDefaultAsync(s => s.SupplierId == supplier.SupplierId && s.SectionCode == "HEADER");
            Assert.NotNull(status);
            Assert.Equal(SectionStatus.Completed, status.Status);

            var history = await db.SupplierSubmissionHistory.FirstOrDefaultAsync(h => h.SupplierId == supplier.SupplierId && h.Action == "SectionSaved" && h.Remarks == "HEADER");
            Assert.NotNull(history);
        }

        [Fact]
        public async Task Header_MissingName_Returns400_AndPersistsNothing()
        {
            var supplier = await SeedSupplier("HD2");
            var client = CreateClient(TokenFor(supplier));

            var dto = new HeaderSectionDto { SupplierName = "" };
            var res = await client.PutAsJsonAsync("/api/supplier/form/header", dto);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var header = await db.SupplierHeaderInformation.FirstOrDefaultAsync(h => h.SupplierId == supplier.SupplierId);
            Assert.Null(header);
        }

        // ─── Section A1 Tests ────────────────────────────────────────────────────

        [Fact]
        public async Task SectionA1_SaveAndReload_ReturnsData()
        {
            var supplier = await SeedSupplier("A1S");
            var client = CreateClient(TokenFor(supplier));

            var dto = new SectionA1Dto
            {
                LegalName = "Emirates Trading LLC",
                TradingNameDiffers = true,
                TradingName = "Emirates Store",
                LegalForm = "LLC",
                CountryOfIncorporation = "AE",
                TradeLicenceNumber = "TL-12345",
                LicenceIssuingAuthority = "DET Dubai",
                LicenceIssueDate = DateTime.UtcNow.Date.AddYears(-1),
                LicenceExpiryDate = DateTime.UtcNow.Date.AddYears(1),
                CorporateTaxNumber = "TAX-123",
                IsVatRegistered = true,
                VatRegistrationNumber = "100200300400003",
                Website = "https://emirates.ae",
                MainTelephoneNumber = "+97141234567",
                GeneralEmailAddress = "info@emirates.ae"
            };

            var putRes = await client.PutAsJsonAsync("/api/supplier/form/section-a1", dto);
            Assert.Equal(HttpStatusCode.OK, putRes.StatusCode);

            var getRes = await client.GetAsync("/api/supplier/form/section-a1");
            Assert.Equal(HttpStatusCode.OK, getRes.StatusCode);
            var getData = await getRes.Content.ReadFromJsonAsync<SectionA1Dto>();
            Assert.NotNull(getData);
            Assert.Equal("Emirates Trading LLC", getData.LegalName);
            Assert.Equal("Emirates Store", getData.TradingName);
            Assert.True(getData.IsVatRegistered);
        }

        [Fact]
        public async Task SectionA1_ConditionalValidation_EnforcesRules()
        {
            var supplier = await SeedSupplier("A1C");
            var client = CreateClient(TokenFor(supplier));

            // 1. TradingNameDiffers = true but TradingName missing -> 400
            var dto = new SectionA1Dto
            {
                LegalName = "Test LLC",
                TradingNameDiffers = true,
                TradingName = "",
                LegalForm = "LLC",
                CountryOfIncorporation = "AE",
                TradeLicenceNumber = "TL-1",
                LicenceIssuingAuthority = "Auth",
                LicenceIssueDate = DateTime.UtcNow.Date.AddDays(-10),
                LicenceExpiryDate = DateTime.UtcNow.Date.AddYears(1),
                CorporateTaxNumber = "CT-1",
                Website = "https://test.ae",
                MainTelephoneNumber = "12345678",
                GeneralEmailAddress = "test@test.ae"
            };
            var res1 = await client.PutAsJsonAsync("/api/supplier/form/section-a1", dto);
            Assert.Equal(HttpStatusCode.BadRequest, res1.StatusCode);

            // 2. VAT Registered = true but VAT number missing -> 400
            dto.TradingNameDiffers = false;
            dto.IsVatRegistered = true;
            dto.VatRegistrationNumber = "";
            var res2 = await client.PutAsJsonAsync("/api/supplier/form/section-a1", dto);
            Assert.Equal(HttpStatusCode.BadRequest, res2.StatusCode);

            // 3. Expiry date before or equal to issue date -> 400
            dto.IsVatRegistered = false;
            dto.LicenceExpiryDate = dto.LicenceIssueDate;
            var res3 = await client.PutAsJsonAsync("/api/supplier/form/section-a1", dto);
            Assert.Equal(HttpStatusCode.BadRequest, res3.StatusCode);
        }

        // ─── Section A2 Tests ────────────────────────────────────────────────────

        [Fact]
        public async Task SectionA2_SaveAndReload_HandlesSameAndDifferentPlaceOfBusiness()
        {
            var supplier = await SeedSupplier("A2S");
            var client = CreateClient(TokenFor(supplier));

            // IsActualSameAsRegistered = true -> actual place mirrors registered
            var dto = new SectionA2Dto
            {
                IsActualSameAsRegistered = true,
                RegisteredAddress = "Building 12, Business Bay, Dubai",
                AddressLine1 = "Building 12",
                City = "Dubai",
                EmirateStateProvince = "Dubai",
                Country = "United Arab Emirates"
            };

            var putRes = await client.PutAsJsonAsync("/api/supplier/form/section-a2", dto);
            Assert.Equal(HttpStatusCode.OK, putRes.StatusCode);
            var putData = await putRes.Content.ReadFromJsonAsync<SectionA2Dto>();
            Assert.NotNull(putData);
            Assert.Equal("Building 12, Business Bay, Dubai", putData.ActualPlaceOfBusiness);

            // IsActualSameAsRegistered = false with missing ActualPlaceOfBusiness -> 400
            dto.IsActualSameAsRegistered = false;
            dto.ActualPlaceOfBusiness = "";
            var badRes = await client.PutAsJsonAsync("/api/supplier/form/section-a2", dto);
            Assert.Equal(HttpStatusCode.BadRequest, badRes.StatusCode);
        }

        // ─── Section A3 Tests ────────────────────────────────────────────────────

        [Fact]
        public async Task SectionA3_SaveAndReload_ConditionalRulesEnforced()
        {
            var supplier = await SeedSupplier("A3S");
            var client = CreateClient(TokenFor(supplier));

            // SellerElectronicAddress filled without scheme ID -> 400
            var dto = new SectionA3Dto
            {
                SupplierLegalNameForEInvoicing = "Test Legal Name",
                LegalRegistrationIdentifier = "CRN-1",
                LegalRegistrationIdentifierType = "CRN",
                CountryCode = "AE",
                EmirateSubdivisionCode = "DU",
                PreferredEInvoicingContactEmail = "inv@test.ae",
                SellerElectronicAddress = "endpoint-1",
                ElectronicAddressSchemeId = "" // Missing!
            };
            var res1 = await client.PutAsJsonAsync("/api/supplier/form/section-a3", dto);
            Assert.Equal(HttpStatusCode.BadRequest, res1.StatusCode);

            // Country Code AE without Emirate subdivision code -> 400
            dto.ElectronicAddressSchemeId = "0198";
            dto.EmirateSubdivisionCode = "";
            var res2 = await client.PutAsJsonAsync("/api/supplier/form/section-a3", dto);
            Assert.Equal(HttpStatusCode.BadRequest, res2.StatusCode);

            // Peppol available without details -> 400
            dto.EmirateSubdivisionCode = "DU";
            dto.IsPeppolIdAvailable = true;
            dto.PeppolIdEndpointDetails = "";
            var res3 = await client.PutAsJsonAsync("/api/supplier/form/section-a3", dto);
            Assert.Equal(HttpStatusCode.BadRequest, res3.StatusCode);

            // Valid payload -> 200
            dto.PeppolIdEndpointDetails = "peppol-id-99";
            var validRes = await client.PutAsJsonAsync("/api/supplier/form/section-a3", dto);
            Assert.Equal(HttpStatusCode.OK, validRes.StatusCode);
        }

        // ─── Cross-Supplier Isolation & Concurrency & Lock Tests ─────────────────

        [Fact]
        public async Task Isolation_SupplierACannotReadOrWriteSupplierB()
        {
            var supA = await SeedSupplier("ISOLA");
            var supB = await SeedSupplier("ISOLB");

            var clientA = CreateClient(TokenFor(supA));
            var clientB = CreateClient(TokenFor(supB));

            // Save A's Header
            await clientA.PutAsJsonAsync("/api/supplier/form/header", new HeaderSectionDto { SupplierName = "Company A" });

            // B gets header -> still has default username, not A's data
            var resB = await clientB.GetAsync("/api/supplier/form/header");
            var dataB = await resB.Content.ReadFromJsonAsync<HeaderSectionDto>();
            Assert.NotNull(dataB);
            Assert.NotEqual("Company A", dataB.SupplierName);
            Assert.Equal(supB.Username, dataB.SupplierName);
        }

        [Fact]
        public async Task FormLocked_Returns403_WhenSubmittedOrApproved()
        {
            // Submitted before Admin approval remains editable
            var submittedSupplier = await SeedSupplier("SUB1", OverallStatus.FormSubmitted);
            var submittedClient = CreateClient(TokenFor(submittedSupplier));
            var editRes = await submittedClient.PutAsJsonAsync("/api/supplier/form/header", new HeaderSectionDto { SupplierName = "Edited After Submit" });
            Assert.Equal(HttpStatusCode.OK, editRes.StatusCode);

            // Once Approved by Admin, editing is permanently locked
            var supplier = await SeedSupplier("LCK1", OverallStatus.Approved);
            var client = CreateClient(TokenFor(supplier));

            var res = await client.PutAsJsonAsync("/api/supplier/form/header", new HeaderSectionDto { SupplierName = "Locked" });
            Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
            var body = await res.Content.ReadAsStringAsync();
            Assert.Contains("FORM_LOCKED", body);
        }

        [Fact]
        public async Task AdditionalInformationRequired_AllowsSaving()
        {
            var supplier = await SeedSupplier("AIR1", OverallStatus.AdditionalInformationRequired);
            var client = CreateClient(TokenFor(supplier));

            var res = await client.PutAsJsonAsync("/api/supplier/form/header", new HeaderSectionDto { SupplierName = "Updated Under Review" });
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        }

        [Fact]
        public async Task StaleVersion_Returns409()
        {
            var supplier = await SeedSupplier("STALE");
            var client = CreateClient(TokenFor(supplier));

            // First save
            var res1 = await client.PutAsJsonAsync("/api/supplier/form/header", new HeaderSectionDto { SupplierName = "Version 1" });
            var data1 = await res1.Content.ReadFromJsonAsync<HeaderSectionDto>();
            Assert.NotNull(data1);

            // Attempt save with stale UpdatedAt from the past
            data1.SupplierName = "Version 2 Stale";
            data1.UpdatedAt = DateTime.UtcNow.AddMinutes(-10);

            var res2 = await client.PutAsJsonAsync("/api/supplier/form/header", data1);
            Assert.Equal(HttpStatusCode.Conflict, res2.StatusCode);
            var body = await res2.Content.ReadAsStringAsync();
            Assert.Contains("SECTION_CHANGED", body);
        }

        [Fact]
        public async Task RestrictedToken_Returns403_NoToken_Returns401()
        {
            var supplier = await SeedSupplier("RESTRICT", pwdChanged: false);
            var clientRestricted = CreateClient(TokenFor(supplier));
            var clientNoAuth = CreateClient(null);

            var res403 = await clientRestricted.GetAsync("/api/supplier/form/header");
            Assert.Equal(HttpStatusCode.Forbidden, res403.StatusCode);

            var res401 = await clientNoAuth.GetAsync("/api/supplier/form/header");
            Assert.Equal(HttpStatusCode.Unauthorized, res401.StatusCode);
        }
    }
}
