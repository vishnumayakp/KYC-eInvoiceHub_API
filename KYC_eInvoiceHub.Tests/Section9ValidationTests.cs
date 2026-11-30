using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Validation;
using KYC_eInvoiceHub.Business.Validators.Sections;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace KYC_eInvoiceHub.Tests
{
    public class Section9ValidationTests : IClassFixture<FormApiFactory>
    {
        private readonly FormApiFactory _factory;

        public Section9ValidationTests(FormApiFactory factory)
        {
            _factory = factory;
        }

        private static JsonDocument LoadSharedVectors()
        {
            var baseDir = AppContext.BaseDirectory;
            // Search upwards for TestVectors/validation-vectors.json
            var dir = new DirectoryInfo(baseDir);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, "TestVectors", "validation-vectors.json");
                if (File.Exists(candidate))
                    return JsonDocument.Parse(File.ReadAllText(candidate));

                var candidate2 = Path.Combine(dir.FullName, "KYC_eInvoiceHub.Tests", "TestVectors", "validation-vectors.json");
                if (File.Exists(candidate2))
                    return JsonDocument.Parse(File.ReadAllText(candidate2));

                dir = dir.Parent;
            }
            throw new FileNotFoundException("Could not find TestVectors/validation-vectors.json");
        }

        // ─── 1. Shared Test Vectors (IBAN, SWIFT, TRN, Email, Phone, Website, Currency, Country, Value) ───

        [Fact]
        public void SharedVectors_Iban_Valid_Invalid_And_Normalization()
        {
            using var doc = LoadSharedVectors();
            var ibanNode = doc.RootElement.GetProperty("iban");

            foreach (var item in ibanNode.GetProperty("valid").EnumerateArray())
            {
                var raw = item.GetProperty("raw").GetString();
                var country = item.GetProperty("bankCountry").GetString();
                var acc = item.GetProperty("accountNumber").ValueKind == JsonValueKind.Null
                    ? null
                    : item.GetProperty("accountNumber").GetString();

                var err = ValidationRules.ValidateIban(raw, country, acc);
                Assert.Null(err);
            }

            foreach (var item in ibanNode.GetProperty("invalid").EnumerateArray())
            {
                var raw = item.GetProperty("raw").GetString();
                var country = item.GetProperty("bankCountry").GetString();
                var acc = item.GetProperty("accountNumber").ValueKind == JsonValueKind.Null
                    ? null
                    : item.GetProperty("accountNumber").GetString();

                var err = ValidationRules.ValidateIban(raw, country, acc);
                Assert.NotNull(err);
            }

            foreach (var item in ibanNode.GetProperty("normalization").EnumerateArray())
            {
                var raw = item.GetProperty("raw").GetString()!;
                var expected = item.GetProperty("expected").GetString()!;
                Assert.Equal(expected, ValidationRules.NormalizeIban(raw));
            }
        }

        [Fact]
        public void SharedVectors_Swift_Valid_And_Invalid()
        {
            using var doc = LoadSharedVectors();
            var swiftNode = doc.RootElement.GetProperty("swift");

            foreach (var item in swiftNode.GetProperty("valid").EnumerateArray())
            {
                var val = item.GetProperty("value").GetString();
                Assert.Null(ValidationRules.ValidateSwift(val));
            }

            foreach (var item in swiftNode.GetProperty("invalid").EnumerateArray())
            {
                var val = item.GetProperty("value").GetString();
                Assert.NotNull(ValidationRules.ValidateSwift(val));
            }
        }

        [Fact]
        public void SharedVectors_Trn_Valid_And_Invalid()
        {
            using var doc = LoadSharedVectors();
            var trnNode = doc.RootElement.GetProperty("trn");

            foreach (var item in trnNode.GetProperty("valid").EnumerateArray())
            {
                var val = item.GetProperty("value").GetString();
                Assert.Null(ValidationRules.ValidateTrn(val));
                Assert.Null(ValidationRules.ValidateTrnRequired(val));
            }

            foreach (var item in trnNode.GetProperty("invalid").EnumerateArray())
            {
                var val = item.GetProperty("value").GetString();
                var err = ValidationRules.ValidateTrn(val);
                Assert.NotNull(err);
                Assert.Contains("UAE TRN must be 15 digits", err);
            }
        }

        [Fact]
        public void SharedVectors_Email_Phone_Website_Currency_Country_TransactionValue()
        {
            using var doc = LoadSharedVectors();
            var root = doc.RootElement;

            // Email
            foreach (var item in root.GetProperty("email").GetProperty("valid").EnumerateArray())
                Assert.Null(ValidationRules.ValidateEmail(item.GetProperty("value").GetString()));
            foreach (var item in root.GetProperty("email").GetProperty("invalid").EnumerateArray())
                Assert.NotNull(ValidationRules.ValidateEmail(item.GetProperty("value").GetString()));

            // Phone
            foreach (var item in root.GetProperty("phone").GetProperty("valid").EnumerateArray())
                Assert.Null(ValidationRules.ValidatePhone(item.GetProperty("value").GetString()));
            foreach (var item in root.GetProperty("phone").GetProperty("invalid").EnumerateArray())
                Assert.NotNull(ValidationRules.ValidatePhone(item.GetProperty("value").GetString()));

            // Website
            foreach (var item in root.GetProperty("website").GetProperty("valid").EnumerateArray())
                Assert.Null(ValidationRules.ValidateWebsite(item.GetProperty("value").GetString()));
            foreach (var item in root.GetProperty("website").GetProperty("invalid").EnumerateArray())
                Assert.NotNull(ValidationRules.ValidateWebsite(item.GetProperty("value").GetString()));

            // Currency
            foreach (var item in root.GetProperty("currency").GetProperty("valid").EnumerateArray())
                Assert.Null(ValidationRules.ValidateCurrency(item.GetString()));
            foreach (var item in root.GetProperty("currency").GetProperty("invalid").EnumerateArray())
                Assert.NotNull(ValidationRules.ValidateCurrency(item.GetString()));

            // CountryCode
            foreach (var item in root.GetProperty("countryCode").GetProperty("valid").EnumerateArray())
                Assert.Null(ValidationRules.ValidateCountryCode(item.GetString()));
            foreach (var item in root.GetProperty("countryCode").GetProperty("invalid").EnumerateArray())
                Assert.NotNull(ValidationRules.ValidateCountryCode(item.GetString()));

            // TransactionValue
            foreach (var item in root.GetProperty("transactionValue").GetProperty("valid").EnumerateArray())
                Assert.Null(ValidationRules.ValidateTransactionValue(item.GetDecimal()));
            foreach (var item in root.GetProperty("transactionValue").GetProperty("invalid").EnumerateArray())
                Assert.NotNull(ValidationRules.ValidateTransactionValue(item.GetDecimal()));
        }

        [Fact]
        public void Dates_And_FreeText_Rules_Enforced()
        {
            var today = DateTime.UtcNow.Date;

            // Licence Issue Date: future invalid, today/past valid
            Assert.NotNull(ValidationRules.ValidateLicenceIssueDate(today.AddDays(1)));
            Assert.Null(ValidationRules.ValidateLicenceIssueDate(today));
            Assert.Null(ValidationRules.ValidateLicenceIssueDate(today.AddYears(-1)));

            // Licence Expiry Date: before issue invalid, same as issue invalid, expired invalid, future valid
            var issue = today.AddYears(-2);
            Assert.NotNull(ValidationRules.ValidateLicenceExpiryDate(issue, issue.AddDays(-1)));
            Assert.NotNull(ValidationRules.ValidateLicenceExpiryDate(issue, issue));
            Assert.NotNull(ValidationRules.ValidateLicenceExpiryDate(issue, today.AddDays(-1))); // expired
            Assert.Null(ValidationRules.ValidateLicenceExpiryDate(issue, today.AddDays(30)));

            // Declaration Date: future invalid, today/past valid
            Assert.NotNull(ValidationRules.ValidateDeclarationDate(today.AddDays(1)));
            Assert.Null(ValidationRules.ValidateDeclarationDate(today));

            // Free text: control characters and max lengths
            Assert.NotNull(ValidationRules.ValidateFreeText("Bad\u0007Name", "Legal Name", 250));
            Assert.NotNull(ValidationRules.ValidateFreeText(new string('A', 251), "Legal Name", 250));
            Assert.Null(ValidationRules.ValidateFreeText(new string('A', 250), "Legal Name", 250));
        }

        // ─── 2. Section Validators Conditional Rules (True & False Cases) ───

        [Fact]
        public void SectionValidators_AllConditionalRules_TrueAndFalseCases()
        {
            // A1: VAT Registered requires 15-digit TRN; TradingNameDiffers requires TradingName
            var a1Val = new SectionA1Validator();
            var a1 = new SectionA1Dto
            {
                LegalName = "Safari Supplier LLC",
                TradingNameDiffers = true,
                TradingName = "",
                LegalForm = "LLC",
                CountryOfIncorporation = "AE",
                TradeLicenceNumber = "TL-100",
                LicenceIssuingAuthority = "DET",
                LicenceIssueDate = DateTime.UtcNow.Date.AddMonths(-6),
                LicenceExpiryDate = DateTime.UtcNow.Date.AddMonths(6),
                CorporateTaxNumber = "CT-100",
                IsVatRegistered = true,
                VatRegistrationNumber = "12345", // invalid TRN
                Website = "https://safari.ae",
                MainTelephoneNumber = "+971 4 123 4567",
                GeneralEmailAddress = "info@safari.ae"
            };
            var rA1Bad = a1Val.Validate(a1);
            Assert.False(rA1Bad.IsValid);
            Assert.Contains(rA1Bad.Errors, e => e.PropertyName == "TradingName");
            Assert.Contains(rA1Bad.Errors, e => e.PropertyName == "VatRegistrationNumber");

            a1.TradingName = "Safari Trade";
            a1.VatRegistrationNumber = "100012345600003";
            Assert.True(a1Val.Validate(a1).IsValid);

            // A2: IsActualSameAsRegistered = false requires ActualPlaceOfBusiness
            var a2Val = new SectionA2Validator();
            var a2 = new SectionA2Dto
            {
                IsActualSameAsRegistered = false,
                RegisteredAddress = "Reg Addr",
                ActualPlaceOfBusiness = "",
                AddressLine1 = "Line 1",
                City = "Dubai",
                EmirateStateProvince = "Dubai",
                Country = "UAE"
            };
            Assert.False(a2Val.Validate(a2).IsValid);
            a2.ActualPlaceOfBusiness = "Warehouse 4, Jebel Ali";
            Assert.True(a2Val.Validate(a2).IsValid);

            // A3: SellerElectronicAddress requires SchemeId; CountryCode AE requires Subdivision; Peppol requires Details
            var a3Val = new SectionA3Validator();
            var a3 = new SectionA3Dto
            {
                SupplierLegalNameForEInvoicing = "Safari Supplier LLC",
                SellerTaxIdentifierTrn = "100012345600003",
                SellerElectronicAddress = "0198:100012345600003",
                ElectronicAddressSchemeId = "",
                LegalRegistrationIdentifier = "TL-100",
                LegalRegistrationIdentifierType = "TLN",
                CountryCode = "AE",
                EmirateSubdivisionCode = "",
                PreferredEInvoicingContactEmail = "einv@safari.ae",
                IsPeppolIdAvailable = true,
                PeppolIdEndpointDetails = ""
            };
            var rA3Bad = a3Val.Validate(a3);
            Assert.False(rA3Bad.IsValid);
            Assert.Contains(rA3Bad.Errors, e => e.PropertyName == "ElectronicAddressSchemeId");
            Assert.Contains(rA3Bad.Errors, e => e.PropertyName == "EmirateSubdivisionCode");
            Assert.Contains(rA3Bad.Errors, e => e.PropertyName == "PeppolIdEndpointDetails");

            a3.ElectronicAddressSchemeId = "0198";
            a3.EmirateSubdivisionCode = "DU";
            a3.PeppolIdEndpointDetails = "0198:100012345600003";
            Assert.True(a3Val.Validate(a3).IsValid);

            // C: Q1=No, Q2=No, Q3=Yes, Q4=Yes, Q5=Yes each require Details + CommercialExplanation
            var cVal = new SectionCValidator();
            var cHealthy = new SectionCDto
            {
                IsActualPlaceCompatible = true,
                CanBeVerified = true,
                ChangedAddressMoreThanTwice = false,
                ChangedKeyEmployeesMoreThanTwice = false,
                DisproportionateTransactions = false
            };
            Assert.True(cVal.Validate(cHealthy).IsValid);

            var cRisky = new SectionCDto
            {
                IsActualPlaceCompatible = false,
                CanBeVerified = false,
                ChangedAddressMoreThanTwice = true,
                ChangedKeyEmployeesMoreThanTwice = true,
                DisproportionateTransactions = true
            };
            var rCBad = cVal.Validate(cRisky);
            Assert.False(rCBad.IsValid);
            Assert.Equal(6, rCBad.Errors.Count); // 5 details + 1 commercial explanation

            cRisky.ActualPlaceCompatibleDetails = "Reason 1";
            cRisky.CanBeVerifiedDetails = "Reason 2";
            cRisky.ChangedAddressDetails = "Reason 3";
            cRisky.ChangedKeyEmployeesDetails = "Reason 4";
            cRisky.DisproportionateTransactionsDetails = "Reason 5";
            cRisky.CommercialExplanation = "Full commercial explanation.";
            Assert.True(cVal.Validate(cRisky).IsValid);

            // D: Intermediary and Third-Party Payment explanations required when true
            var dVal = new SectionDValidator();
            var d = new SectionDDto
            {
                NatureOfBusiness = "Wholesale",
                MainProductsServices = "FMCG",
                MainBusinessActivities = "Distribution",
                ExpectedAnnualTransactionValue = 500000.50m,
                ExpectedTransactionFrequency = "Monthly",
                CurrencyNormallyUsed = "AED",
                MainCountriesOfOperation = "UAE",
                ActsAsIntermediary = true,
                IntermediaryCommercialReason = "",
                UsesThirdPartyPaymentAccounts = true,
                ThirdPartyPaymentExplanation = ""
            };
            var rDBad = dVal.Validate(d);
            Assert.False(rDBad.IsValid);
            Assert.Contains(rDBad.Errors, e => e.PropertyName == "IntermediaryCommercialReason");
            Assert.Contains(rDBad.Errors, e => e.PropertyName == "ThirdPartyPaymentExplanation");

            d.IntermediaryCommercialReason = "Authorised regional distributor";
            d.ThirdPartyPaymentExplanation = "Group treasury company";
            Assert.True(dVal.Validate(d).IsValid);

            // E: Bank Validator with IBAN and SWIFT
            var eVal = new SectionEValidator();
            var eDto = new SectionEDto
            {
                BankName = "Emirates NBD",
                BankCountry = "AE",
                AccountHolderName = "Safari Supplier LLC",
                IBAN = "AE070331234567890123456",
                SwiftBic = "EBILAEADXXX",
                Currency = "AED",
                BelongsToSupplierForBusiness = true
            };
            Assert.True(eVal.Validate(eDto).IsValid);

            // H: Declaration requires 3 checkboxes + non-future date
            var hVal = new SectionHValidator();
            var hDto = new SectionHDto
            {
                ConfirmTrueAccurate = true,
                UndertakeNotifyChanges = true,
                UnderstandComplianceUse = false,
                AuthorisedSignatoryName = "John Doe",
                Designation = "Managing Director",
                DeclarationDate = DateTime.UtcNow.Date.AddDays(1)
            };
            Assert.False(hVal.Validate(hDto).IsValid);
            hDto.UnderstandComplianceUse = true;
            hDto.DeclarationDate = DateTime.UtcNow.Date;
            Assert.True(hVal.Validate(hDto).IsValid);
        }

        // ─── 3. Cross-Section Validator Rules ───

        [Fact]
        public void CrossSectionValidator_AllSixRules_ProduceExpectedErrorsAndWarnings()
        {
            var a1 = new SectionA1Dto
            {
                LegalName = "Alpha Legal LLC",
                IsVatRegistered = true,
                VatRegistrationNumber = "100012345600003"
            };
            var a3 = new SectionA3Dto
            {
                SupplierLegalNameForEInvoicing = "Alpha E-Invoice Name", // mismatch -> warning
                SellerTaxIdentifierTrn = "100099999900003" // mismatch -> warning on save, error on submit
            };
            var d = new SectionDDto { UsesThirdPartyPaymentAccounts = true };
            var e = new SectionEDto { BankCountry = "AE", IBAN = "GB82WEST12345698765432" };
            var f = new SectionFDto { UaeBankConfirmationAttached = "Yes" };

            // On Save (isSubmission = false): TRN mismatch is warning, LegalName mismatch is warning
            var saveCheck = CrossSectionValidator.Validate(a1, a3, d, e, f, Array.Empty<string>(), isSubmission: false);
            Assert.Contains(saveCheck.Warnings, w => w.SectionCode == "A3" && w.FieldName == "SellerTaxIdentifierTrn");
            Assert.Contains(saveCheck.Warnings, w => w.SectionCode == "A3" && w.FieldName == "SupplierLegalNameForEInvoicing");
            Assert.Contains(saveCheck.Errors, err => err.SectionCode == "G" && err.FieldName == "UAE_BANK_CONFIRMATION");
            Assert.Contains(saveCheck.Errors, err => err.SectionCode == "G" && err.FieldName == "OTHER_SUPPORTING");
            Assert.Contains(saveCheck.Errors, err => err.SectionCode == "E" && err.FieldName == "IBAN");

            // On Submit (isSubmission = true): TRN mismatch becomes an Error
            var submitCheck = CrossSectionValidator.Validate(a1, a3, d, e, f, Array.Empty<string>(), isSubmission: true);
            Assert.Contains(submitCheck.Errors, err => err.SectionCode == "A3" && err.FieldName == "SellerTaxIdentifierTrn");

            // VAT registered = Yes requires TRN in both A1 and A3
            var a1MissingTrn = new SectionA1Dto { LegalName = "Same LLC", IsVatRegistered = true, VatRegistrationNumber = null };
            var a3MissingTrn = new SectionA3Dto { SupplierLegalNameForEInvoicing = "Same LLC", SellerTaxIdentifierTrn = null };
            var vatCheck = CrossSectionValidator.Validate(a1MissingTrn, a3MissingTrn, null, null, null, Array.Empty<string>(), isSubmission: true);
            Assert.Contains(vatCheck.Errors, err => err.SectionCode == "A1" && err.FieldName == "VatRegistrationNumber");
            Assert.Contains(vatCheck.Errors, err => err.SectionCode == "A3" && err.FieldName == "SellerTaxIdentifierTrn");
        }

        // ─── 4. API Normalization on Save & Warnings in Save Response ───

        [Fact]
        public async Task SaveEndpoints_NormalizeFields_AndReturnCrossSectionWarnings()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

            var supplier = new Supplier
            {
                SupplierCode = "S9-" + Guid.NewGuid().ToString("N")[..6],
                Username = "S9Supplier",
                Email = "s9@example.com",
                PasswordHash = "hash",
                IsDefaultPassword = false,
                OverallStatus = OverallStatus.Draft
            };
            db.Suppliers.Add(supplier);
            await db.SaveChangesAsync();

            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", jwt.GenerateSupplierToken(supplier).Token);

            // 1. Save Section A1 with uppercase email and multi-space phone
            var a1Dto = new SectionA1Dto
            {
                LegalName = "Alpha Trading LLC",
                TradingNameDiffers = false,
                LegalForm = "LLC",
                CountryOfIncorporation = "AE",
                TradeLicenceNumber = "TL-900",
                LicenceIssuingAuthority = "DET",
                LicenceIssueDate = DateTime.UtcNow.Date.AddYears(-1),
                LicenceExpiryDate = DateTime.UtcNow.Date.AddYears(1),
                CorporateTaxNumber = "CT-900",
                IsVatRegistered = true,
                VatRegistrationNumber = "100012345600003",
                Website = "https://alpha.ae",
                MainTelephoneNumber = "  +971   4   123  4567  ",
                GeneralEmailAddress = "  INFO@ALPHA.AE  "
            };
            var resA1 = await client.PutAsJsonAsync("/api/supplier/form/section-a1", a1Dto);
            Assert.Equal(HttpStatusCode.OK, resA1.StatusCode);
            var savedA1 = await resA1.Content.ReadFromJsonAsync<SectionA1Dto>();
            Assert.NotNull(savedA1);
            Assert.Equal("info@alpha.ae", savedA1.GeneralEmailAddress);
            Assert.Equal("+971 4 123 4567", savedA1.MainTelephoneNumber);

            // 2. Save Section A3 with a different TRN and Legal Name -> returns 200 OK with warnings
            var a3Dto = new SectionA3Dto
            {
                SupplierLegalNameForEInvoicing = "Alpha Different Name LLC",
                SellerTaxIdentifierTrn = "100099999900003",
                LegalRegistrationIdentifier = "TL-900",
                LegalRegistrationIdentifierType = "TLN",
                CountryCode = "AE",
                EmirateSubdivisionCode = "DU",
                PreferredEInvoicingContactEmail = "  EINV@ALPHA.AE "
            };
            var resA3 = await client.PutAsJsonAsync("/api/supplier/form/section-a3", a3Dto);
            Assert.Equal(HttpStatusCode.OK, resA3.StatusCode);
            var savedA3 = await resA3.Content.ReadFromJsonAsync<SectionA3Dto>();
            Assert.NotNull(savedA3);
            Assert.Equal("einv@alpha.ae", savedA3.PreferredEInvoicingContactEmail);
            Assert.NotNull(savedA3.Warnings);
            Assert.True(savedA3.Warnings.ContainsKey("sellerTaxIdentifierTrn"));
            Assert.True(savedA3.Warnings.ContainsKey("supplierLegalNameForEInvoicing"));

            // 3. Save Section E with lowercase & spaced IBAN and SWIFT -> normalized on save
            var eDto = new SectionEDto
            {
                BankName = "Emirates NBD",
                BankCountry = "ae",
                AccountHolderName = "Alpha Trading LLC",
                IBAN = "ae07 0331 2345 6789 0123 456",
                SwiftBic = "ebil aead xxx",
                Currency = "aed",
                BelongsToSupplierForBusiness = true
            };
            var resE = await client.PutAsJsonAsync("/api/supplier/form/section-e", eDto);
            Assert.Equal(HttpStatusCode.OK, resE.StatusCode);
            var savedE = await resE.Content.ReadFromJsonAsync<SectionEDto>();
            Assert.NotNull(savedE);
            Assert.Equal("AE070331234567890123456", savedE.IBAN);
            Assert.Equal("EBILAEADXXX", savedE.SwiftBic);
            Assert.Equal("AE", savedE.BankCountry);
            Assert.Equal("AED", savedE.Currency);
        }
    }
}
