using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KYC_eInvoiceHub.Tests
{
    public class Section8aFileStorageTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly LocalFileStorageService _service;

        public Section8aFileStorageTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "StorageTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _service = new LocalFileStorageService(_tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDir))
            {
                try { Directory.Delete(_tempDir, true); } catch { }
            }
        }

        [Fact]
        public async Task SaveAsync_SavesUnderSupplierFolder_AndRetrievesFile()
        {
            var content = "Test PDF Document File Content"u8.ToArray();
            using var ms = new MemoryStream(content);

            var key = await _service.SaveAsync(ms, 42, "contract.pdf");
            Assert.StartsWith("42/", key.Replace('\\', '/'));

            var fullPath = _service.GetFullPath(key);
            Assert.True(File.Exists(fullPath));

            using var readStream = await _service.OpenReadAsync(key);
            using var msRead = new MemoryStream();
            await readStream.CopyToAsync(msRead);
            Assert.Equal(content, msRead.ToArray());
        }

        [Fact]
        public void PathTraversal_Attempts_AreRejected()
        {
            Assert.Throws<UnauthorizedAccessException>(() => _service.GetFullPath("../../etc/passwd"));
            Assert.Throws<UnauthorizedAccessException>(() => _service.GetFullPath("..\\..\\windows\\system32"));
            Assert.Throws<UnauthorizedAccessException>(() => _service.GetFullPath("C:\\Windows\\System32\\cmd.exe"));
        }

        [Fact]
        public async Task DeleteAsync_RemovesFile()
        {
            var content = "Content to delete"u8.ToArray();
            using var ms = new MemoryStream(content);
            var key = await _service.SaveAsync(ms, 10, "doc.pdf");

            Assert.True(await _service.ExistsAsync(key));
            var deleted = await _service.DeleteAsync(key);
            Assert.True(deleted);
            Assert.False(await _service.ExistsAsync(key));
        }
    }

    public class Section8aFileValidatorTests
    {
        [Fact]
        public void Valid_Pdf_Jpg_Png_Passes()
        {
            // Valid PDF: %PDF
            var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.7 file content here");
            using var pdfStream = new MemoryStream(pdfBytes);
            var pdfRes = FileValidator.Validate(pdfStream, "trade_licence.pdf", "application/pdf");
            Assert.True(pdfRes.IsValid);
            Assert.Equal("application/pdf", pdfRes.ContentType);
            Assert.Equal(".pdf", pdfRes.Extension);

            // Valid PNG: 89 50 4E 47
            var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00 };
            using var pngStream = new MemoryStream(pngBytes);
            var pngRes = FileValidator.Validate(pngStream, "stamp.png", "image/png");
            Assert.True(pngRes.IsValid);
            Assert.Equal("image/png", pngRes.ContentType);

            // Valid JPEG: FF D8 FF
            var jpgBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 };
            using var jpgStream = new MemoryStream(jpgBytes);
            var jpgRes = FileValidator.Validate(jpgStream, "photo.jpg", "image/jpeg");
            Assert.True(jpgRes.IsValid);
            Assert.Equal("image/jpeg", jpgRes.ContentType);
        }

        [Fact]
        public void FakeExtension_AndMismatchedMagicBytes_Rejected()
        {
            // Executable renamed to .pdf
            var exeBytes = Encoding.ASCII.GetBytes("MZ\x90\x00\x03\x00\x00\x00This is an exe");
            using var ms = new MemoryStream(exeBytes);
            var res = FileValidator.Validate(ms, "dangerous.pdf", "application/pdf");
            Assert.False(res.IsValid);
            Assert.Contains("File content does not match any accepted format", res.ErrorMessage);
        }

        [Fact]
        public void DoubleExtension_And_ControlCharacters_Rejected()
        {
            var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.7");
            using var ms1 = new MemoryStream(pdfBytes);
            var res1 = FileValidator.Validate(ms1, "file.pdf.exe", "application/pdf");
            Assert.False(res1.IsValid);
            Assert.Contains("Double file extensions are not allowed", res1.ErrorMessage);

            using var ms2 = new MemoryStream(pdfBytes);
            var res2 = FileValidator.Validate(ms2, "file\tbad.pdf", "application/pdf");
            Assert.False(res2.IsValid);
            Assert.Contains("control characters", res2.ErrorMessage);
        }

        [Fact]
        public void EmptyFile_And_Oversize_Rejected()
        {
            using var emptyStream = new MemoryStream();
            var emptyRes = FileValidator.Validate(emptyStream, "empty.pdf", "application/pdf");
            Assert.False(emptyRes.IsValid);
            Assert.Contains("empty", emptyRes.ErrorMessage);

            var pdfHeader = Encoding.ASCII.GetBytes("%PDF-1.7");
            var bigBytes = new byte[2000];
            Array.Copy(pdfHeader, bigBytes, pdfHeader.Length);
            using var bigStream = new MemoryStream(bigBytes);
            var overRes = FileValidator.Validate(bigStream, "big.pdf", "application/pdf", maxSizeBytes: 1000);
            Assert.False(overRes.IsValid);
            Assert.Contains("exceeds maximum allowed size", overRes.ErrorMessage);
        }
    }

    public class Section8aDocumentRequirementTests
    {
        [Fact]
        public void DocumentRequirement_DynamicRules_EvaluateCorrectly()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            using var context = new AppDbContext(options);
            var service = new DocumentRequirementService(context);

            var supplier = new Supplier { SupplierId = 1, OverallStatus = OverallStatus.Draft };
            var legal = new SupplierLegalInformation
            {
                CertificateOfIncorporationNumber = "COI-123",
                IsVatRegistered = true,
                VatRegistrationNumber = "100200300400003",
                CorporateTaxNumber = "CT-999"
            };
            var profile = new SupplierBusinessProfile
            {
                UsesThirdPartyPaymentAccounts = true
            };
            var enhanced = new SupplierEnhancedVerification
            {
                Threshold375kMet = YesNoNaOption.Yes,
                UaeBankConfirmationAttached = YesNoNaOption.Yes
            };
            var reps = new List<SupplierRepresentative>
            {
                new SupplierRepresentative { RoleType = RepresentativeRole.CompanyHeadCeo, Name = "CEO John" }
            };

            var reqs = service.EvaluateRequirements(supplier, legal, profile, enhanced, reps);

            // All conditional ones triggered:
            Assert.True(reqs[DocumentCatalog.TRADE_LICENCE]);
            Assert.True(reqs[DocumentCatalog.CERT_INCORPORATION]);
            Assert.True(reqs[DocumentCatalog.VAT_CERTIFICATE]);
            Assert.True(reqs[DocumentCatalog.CORP_TAX_EVIDENCE]);
            Assert.True(reqs[DocumentCatalog.REP_ID_COPY]);
            Assert.True(reqs[DocumentCatalog.PROOF_OF_AUTHORITY]);
            Assert.True(reqs[DocumentCatalog.BUSINESS_ADDRESS_EVIDENCE]);
            Assert.True(reqs[DocumentCatalog.BANK_ACCOUNT_EVIDENCE]);
            Assert.True(reqs[DocumentCatalog.UAE_BANK_CONFIRMATION]);
            Assert.False(reqs[DocumentCatalog.PRODUCT_CATALOGUE]); // Optional
            Assert.True(reqs[DocumentCatalog.OTHER_SUPPORTING]);

            // When untriggered:
            var untriggeredLegal = new SupplierLegalInformation
            {
                CertificateOfIncorporationNumber = null,
                IsVatRegistered = false,
                VatRegistrationNumber = null,
                CorporateTaxNumber = string.Empty
            };
            var untriggeredProfile = new SupplierBusinessProfile { UsesThirdPartyPaymentAccounts = false };
            var untriggeredEnhanced = new SupplierEnhancedVerification
            {
                Threshold375kMet = YesNoNaOption.No,
                UaeBankConfirmationAttached = YesNoNaOption.No
            };
            var untriggeredReqs = service.EvaluateRequirements(supplier, untriggeredLegal, untriggeredProfile, untriggeredEnhanced, Array.Empty<SupplierRepresentative>());

            Assert.False(untriggeredReqs[DocumentCatalog.CERT_INCORPORATION]);
            Assert.False(untriggeredReqs[DocumentCatalog.VAT_CERTIFICATE]);
            Assert.False(untriggeredReqs[DocumentCatalog.CORP_TAX_EVIDENCE]);
            Assert.False(untriggeredReqs[DocumentCatalog.REP_ID_COPY]);
            Assert.False(untriggeredReqs[DocumentCatalog.UAE_BANK_CONFIRMATION]);
            Assert.False(untriggeredReqs[DocumentCatalog.OTHER_SUPPORTING]);
        }
    }

    public class Section8aEndpointIntegrationTests : IClassFixture<FormApiFactory>
    {
        private readonly FormApiFactory _factory;

        public Section8aEndpointIntegrationTests(FormApiFactory factory) => _factory = factory;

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

        private string AdminToken()
        {
            using var scope = _factory.Services.CreateScope();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
            var admin = new AdminUser { AdminUserId = 1, Username = "admin", Email = "admin@safari.ae" };
            return jwt.GenerateAdminToken(admin).Token;
        }

        private HttpClient CreateClient(string? token = null)
        {
            var client = _factory.CreateClient();
            if (token != null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        [Fact]
        public async Task Upload_ReplacesExistingDocument_AndDeletesOld()
        {
            var supplier = await SeedSupplier("DOC1");
            var client = CreateClient(TokenFor(supplier));

            // Upload initial file
            var content1 = Encoding.ASCII.GetBytes("%PDF-1.7 first upload");
            using var form1 = new MultipartFormDataContent();
            form1.Add(new StringContent(DocumentCatalog.TRADE_LICENCE), "documentTypeCode");
            var fileContent1 = new ByteArrayContent(content1);
            fileContent1.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form1.Add(fileContent1, "file", "licence_v1.pdf");

            var res1 = await client.PostAsync("/api/supplier/form/section-g/upload", form1);
            Assert.Equal(HttpStatusCode.OK, res1.StatusCode);
            var meta1 = await res1.Content.ReadFromJsonAsync<DocumentMetadataDto>();
            Assert.NotNull(meta1);
            Assert.Equal("licence_v1.pdf", meta1.FileName);

            // Upload replacement file
            var content2 = Encoding.ASCII.GetBytes("%PDF-1.7 second upload replacement");
            using var form2 = new MultipartFormDataContent();
            form2.Add(new StringContent(DocumentCatalog.TRADE_LICENCE), "documentTypeCode");
            var fileContent2 = new ByteArrayContent(content2);
            fileContent2.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form2.Add(fileContent2, "file", "licence_v2.pdf");

            var res2 = await client.PostAsync("/api/supplier/form/section-g/upload", form2);
            Assert.Equal(HttpStatusCode.OK, res2.StatusCode);
            var meta2 = await res2.Content.ReadFromJsonAsync<DocumentMetadataDto>();
            Assert.NotNull(meta2);
            Assert.Equal("licence_v2.pdf", meta2.FileName);

            // Verify only one trade licence exists in DB
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var docs = await db.SupplierDocuments.Where(d => d.SupplierId == supplier.SupplierId && d.DocumentTypeCode == DocumentCatalog.TRADE_LICENCE).ToListAsync();
            Assert.Single(docs);
            Assert.Equal("licence_v2.pdf", docs[0].FileName);
        }

        [Fact]
        public async Task SupplierIsolation_CannotDownloadOrDeleteAnotherSupplierDocument()
        {
            var supA = await SeedSupplier("ISODOCA");
            var supB = await SeedSupplier("ISODOCB");

            var clientA = CreateClient(TokenFor(supA));
            var clientB = CreateClient(TokenFor(supB));

            // Upload document for Supplier A
            var contentA = Encoding.ASCII.GetBytes("%PDF-1.7 Secret Document of A");
            using var formA = new MultipartFormDataContent();
            formA.Add(new StringContent(DocumentCatalog.TRADE_LICENCE), "documentTypeCode");
            var fileContentA = new ByteArrayContent(contentA);
            fileContentA.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            formA.Add(fileContentA, "file", "a_licence.pdf");

            var resA = await clientA.PostAsync("/api/supplier/form/section-g/upload", formA);
            var metaA = await resA.Content.ReadFromJsonAsync<DocumentMetadataDto>();
            Assert.NotNull(metaA);

            // Supplier B attempts to download A's document -> 404 (prevent ID probing)
            var dlRes = await clientB.GetAsync($"/api/supplier/form/section-g/{metaA.Id}/download");
            Assert.Equal(HttpStatusCode.NotFound, dlRes.StatusCode);

            // Supplier B attempts to delete A's document -> 404
            var delRes = await clientB.DeleteAsync($"/api/supplier/form/section-g/{metaA.Id}");
            Assert.Equal(HttpStatusCode.NotFound, delRes.StatusCode);
        }

        [Fact]
        public async Task FormLocked_Returns403_AdditionalInfoRequired_AllowsUpload()
        {
            var lockedSup = await SeedSupplier("LCKDOC", OverallStatus.FormSubmitted);
            var clientLocked = CreateClient(TokenFor(lockedSup));

            var content = Encoding.ASCII.GetBytes("%PDF-1.7");
            using var formLocked = new MultipartFormDataContent();
            formLocked.Add(new StringContent(DocumentCatalog.TRADE_LICENCE), "documentTypeCode");
            var fileContent = new ByteArrayContent(content);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            formLocked.Add(fileContent, "file", "test.pdf");

            var resLocked = await clientLocked.PostAsync("/api/supplier/form/section-g/upload", formLocked);
            Assert.Equal(HttpStatusCode.Forbidden, resLocked.StatusCode);
            var body = await resLocked.Content.ReadAsStringAsync();
            Assert.Contains("FORM_LOCKED", body);

            // AdditionalInformationRequired allows upload
            var airSup = await SeedSupplier("AIRDOC", OverallStatus.AdditionalInformationRequired);
            var clientAir = CreateClient(TokenFor(airSup));

            using var formAir = new MultipartFormDataContent();
            formAir.Add(new StringContent(DocumentCatalog.TRADE_LICENCE), "documentTypeCode");
            var fileContentAir = new ByteArrayContent(content);
            fileContentAir.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            formAir.Add(fileContentAir, "file", "test.pdf");

            var resAir = await clientAir.PostAsync("/api/supplier/form/section-g/upload", formAir);
            Assert.Equal(HttpStatusCode.OK, resAir.StatusCode);
        }

        [Fact]
        public async Task SignatureAndStamp_UploadDownloadDelete_Flow()
        {
            var supplier = await SeedSupplier("SIGSTAMP");
            var client = CreateClient(TokenFor(supplier));

            // Upload base64 signature
            var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            var base64 = "data:image/png;base64," + Convert.ToBase64String(pngBytes);
            using var sigForm = new MultipartFormDataContent();
            sigForm.Add(new StringContent(base64), "base64Png");

            var sigRes = await client.PostAsync("/api/supplier/form/signature", sigForm);
            Assert.Equal(HttpStatusCode.OK, sigRes.StatusCode);

            // Download signature
            var dlSigRes = await client.GetAsync("/api/supplier/form/signature");
            Assert.Equal(HttpStatusCode.OK, dlSigRes.StatusCode);
            Assert.Equal("nosniff", dlSigRes.Headers.GetValues("X-Content-Type-Options").FirstOrDefault());

            // Upload stamp
            using var stampForm = new MultipartFormDataContent();
            var stampFileContent = new ByteArrayContent(pngBytes);
            stampFileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            stampForm.Add(stampFileContent, "file", "company_stamp.png");

            var stampRes = await client.PostAsync("/api/supplier/form/company-stamp", stampForm);
            Assert.Equal(HttpStatusCode.OK, stampRes.StatusCode);

            // Download stamp
            var dlStampRes = await client.GetAsync("/api/supplier/form/company-stamp");
            Assert.Equal(HttpStatusCode.OK, dlStampRes.StatusCode);

            // Check Section H status is now Completed if declaration text is valid
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var decl = await db.SupplierDeclarations.FirstOrDefaultAsync(d => d.SupplierId == supplier.SupplierId);
            Assert.NotNull(decl);
            decl.ConfirmTrueAccurate = true;
            decl.UndertakeNotifyChanges = true;
            decl.UnderstandComplianceUse = true;
            decl.AuthorisedSignatoryName = "Authorized Director";
            decl.Designation = "Managing Director";
            await db.SaveChangesAsync();

            var docService = scope.ServiceProvider.GetRequiredService<IDocumentService>();
            await docService.RefreshSectionHStatusAsync(supplier.SupplierId);

            var hStatus = await db.SupplierSectionStatuses.FirstOrDefaultAsync(s => s.SupplierId == supplier.SupplierId && s.SectionCode == SectionCode.H);
            Assert.NotNull(hStatus);
            Assert.Equal(SectionStatus.Completed, hStatus.Status);

            // Delete signature -> Section H drops to Saved
            var delSig = await client.DeleteAsync("/api/supplier/form/signature");
            Assert.Equal(HttpStatusCode.OK, delSig.StatusCode);

            using var scope2 = _factory.Services.CreateScope();
            var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
            var hStatus2 = await db2.SupplierSectionStatuses.FirstOrDefaultAsync(s => s.SupplierId == supplier.SupplierId && s.SectionCode == SectionCode.H);
            Assert.NotNull(hStatus2);
            Assert.Equal(SectionStatus.Saved, hStatus2.Status);
        }

        [Fact]
        public async Task AdminDownload_WorksForAdmin_ForbiddenForOthers()
        {
            var supplier = await SeedSupplier("ADMINDL");
            var supClient = CreateClient(TokenFor(supplier));
            var adminClient = CreateClient(AdminToken());
            var unauthClient = CreateClient(null);

            // Upload doc
            var content = Encoding.ASCII.GetBytes("%PDF-1.7 Document for Admin");
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(DocumentCatalog.TRADE_LICENCE), "documentTypeCode");
            var fileContent = new ByteArrayContent(content);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(fileContent, "file", "admin_check.pdf");

            var res = await supClient.PostAsync("/api/supplier/form/section-g/upload", form);
            var meta = await res.Content.ReadFromJsonAsync<DocumentMetadataDto>();
            Assert.NotNull(meta);

            // Admin download succeeds
            var adminRes = await adminClient.GetAsync($"/api/admin/suppliers/{supplier.SupplierId}/documents/{meta.Id}/download");
            Assert.Equal(HttpStatusCode.OK, adminRes.StatusCode);

            // Supplier access to admin endpoint -> 403
            var supAdminRes = await supClient.GetAsync($"/api/admin/suppliers/{supplier.SupplierId}/documents/{meta.Id}/download");
            Assert.Equal(HttpStatusCode.Forbidden, supAdminRes.StatusCode);

            // Unauthenticated -> 401
            var unauthRes = await unauthClient.GetAsync($"/api/admin/suppliers/{supplier.SupplierId}/documents/{meta.Id}/download");
            Assert.Equal(HttpStatusCode.Unauthorized, unauthRes.StatusCode);
        }

        [Fact]
        public async Task FormResponse_NeverExposesStoredFilePath()
        {
            var supplier = await SeedSupplier("SECPATH");
            var client = CreateClient(TokenFor(supplier));

            // Upload
            var content = Encoding.ASCII.GetBytes("%PDF-1.7 Safe path test");
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(DocumentCatalog.TRADE_LICENCE), "documentTypeCode");
            var fileContent = new ByteArrayContent(content);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(fileContent, "file", "safe.pdf");

            await client.PostAsync("/api/supplier/form/section-g/upload", form);

            // GET /api/supplier/form
            var getFormRes = await client.GetAsync("/api/supplier/form");
            var json = await getFormRes.Content.ReadAsStringAsync();
            Assert.DoesNotContain("StoredFilePath", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Storage/SupplierDocuments", json, StringComparison.OrdinalIgnoreCase);

            // GET /api/supplier/form/section-g
            var getGRes = await client.GetAsync("/api/supplier/form/section-g");
            var gJson = await getGRes.Content.ReadAsStringAsync();
            Assert.DoesNotContain("StoredFilePath", gJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Storage/SupplierDocuments", gJson, StringComparison.OrdinalIgnoreCase);
        }
    }
}
