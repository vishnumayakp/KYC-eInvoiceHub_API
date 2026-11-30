using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KYC_eInvoiceHub.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdminUsers",
                columns: table => new
                {
                    AdminUserId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Username = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminUsers", x => x.AdminUserId);
                });

            migrationBuilder.CreateTable(
                name: "Employees",
                columns: table => new
                {
                    EmployeeId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirstName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Department = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Salary = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Employees", x => x.EmployeeId);
                });

            migrationBuilder.CreateTable(
                name: "Suppliers",
                columns: table => new
                {
                    SupplierId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Username = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsDefaultPassword = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    OverallStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Draft"),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suppliers", x => x.SupplierId);
                });

            migrationBuilder.CreateTable(
                name: "SupplierAddressInformation",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    RegisteredAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActualPlaceOfBusiness = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AddressLine1 = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    AddressLine2 = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EmirateStateProvince = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    POBox = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    IsActualSameAsRegistered = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierAddressInformation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierAddressInformation_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierBankInformation",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BankCountry = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AccountHolderName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    IBAN = table.Column<string>(type: "nvarchar(34)", maxLength: 34, nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SwiftBic = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    BelongsToSupplierForBusiness = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierBankInformation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierBankInformation_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierBusinessProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    NatureOfBusiness = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    MainProductsServices = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    MainBusinessActivities = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ExpectedAnnualTransactionValue = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ExpectedTransactionFrequency = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CurrencyNormallyUsed = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    MainCountriesOfOperation = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ActsAsIntermediary = table.Column<bool>(type: "bit", nullable: false),
                    IntermediaryCommercialReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    UsesThirdPartyPaymentAccounts = table.Column<bool>(type: "bit", nullable: false),
                    ThirdPartyPaymentExplanation = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierBusinessProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierBusinessProfiles_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierDeclarations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    ConfirmTrueAccurate = table.Column<bool>(type: "bit", nullable: false),
                    UndertakeNotifyChanges = table.Column<bool>(type: "bit", nullable: false),
                    UnderstandComplianceUse = table.Column<bool>(type: "bit", nullable: false),
                    AuthorisedSignatoryName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Designation = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    SignatureFilePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DeclarationDate = table.Column<DateTime>(type: "date", nullable: false),
                    CompanyStampFilePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierDeclarations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierDeclarations_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    DocumentTypeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DocumentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RequirementStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StoredFilePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    UploadedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierDocuments_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierEInvoiceInformation",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    SupplierLegalNameForEInvoicing = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    SellerTaxIdentifierTrn = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SellerElectronicAddress = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ElectronicAddressSchemeId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LegalRegistrationIdentifier = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LegalRegistrationIdentifierType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CountryCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    EmirateSubdivisionCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PreferredEInvoicingContactEmail = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ErpAccountingSystemUsed = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    EInvoicingServiceProvider = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsPeppolIdAvailable = table.Column<bool>(type: "bit", nullable: false),
                    PeppolIdEndpointDetails = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierEInvoiceInformation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierEInvoiceInformation_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierEnhancedVerification",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    Threshold375kMet = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    UaeBankConfirmationAttached = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PublicWebsiteAvailable = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ClientReferencesAvailable = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PublicInfoReviewed = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AdverseInfoIdentified = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierEnhancedVerification", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierEnhancedVerification_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierHeaderInformation",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    SupplierName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DateSubmitted = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RecipientCustomer = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SupplierReferenceCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierHeaderInformation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierHeaderInformation_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierInternalVerifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    SupplierCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    StandardVerificationCompleted = table.Column<bool>(type: "bit", nullable: false),
                    EnhancedVerificationRequired = table.Column<bool>(type: "bit", nullable: false),
                    TradeLicenceVerified = table.Column<bool>(type: "bit", nullable: false),
                    TrnVerified = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    AddressVerified = table.Column<bool>(type: "bit", nullable: false),
                    AuthorisedRepresentativeVerified = table.Column<bool>(type: "bit", nullable: false),
                    BankDetailsVerified = table.Column<bool>(type: "bit", nullable: false),
                    SupportingDocumentsComplete = table.Column<bool>(type: "bit", nullable: false),
                    PublicSourceReviewCompleted = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SupplierApproved = table.Column<bool>(type: "bit", nullable: false),
                    AdditionalInformationRequired = table.Column<bool>(type: "bit", nullable: false),
                    AdditionalInformationDetails = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ReferredForTaxComplianceReview = table.Column<bool>(type: "bit", nullable: false),
                    PreparedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ReviewedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ReviewDate = table.Column<DateTime>(type: "date", nullable: true),
                    NextReviewDate = table.Column<DateTime>(type: "date", nullable: true),
                    UpdatedByAdminId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierInternalVerifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierInternalVerifications_AdminUsers_UpdatedByAdminId",
                        column: x => x.UpdatedByAdminId,
                        principalTable: "AdminUsers",
                        principalColumn: "AdminUserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierInternalVerifications_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierLegalInformation",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    LegalName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    TradingName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    LegalForm = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CountryOfIncorporation = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TradeLicenceNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LicenceIssuingAuthority = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LicenceIssueDate = table.Column<DateTime>(type: "date", nullable: false),
                    LicenceExpiryDate = table.Column<DateTime>(type: "date", nullable: false),
                    CertificateOfIncorporationNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CorporateTaxNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsVatRegistered = table.Column<bool>(type: "bit", nullable: false),
                    VatRegistrationNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Website = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    MainTelephoneNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    GeneralEmailAddress = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierLegalInformation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierLegalInformation_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierRepresentatives",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    RoleType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IsMandatory = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierRepresentatives", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierRepresentatives_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierRiskInformation",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    IsActualPlaceCompatible = table.Column<bool>(type: "bit", nullable: false),
                    ActualPlaceCompatibleDetails = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CanBeVerified = table.Column<bool>(type: "bit", nullable: false),
                    CanBeVerifiedDetails = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ChangedAddressMoreThanTwice = table.Column<bool>(type: "bit", nullable: false),
                    ChangedAddressDetails = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ChangedKeyEmployeesMoreThanTwice = table.Column<bool>(type: "bit", nullable: false),
                    ChangedKeyEmployeesDetails = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DisproportionateTransactions = table.Column<bool>(type: "bit", nullable: false),
                    DisproportionateTransactionsDetails = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CommercialExplanation = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierRiskInformation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierRiskInformation_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierSectionStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    SectionCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "NotStarted"),
                    LastSavedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierSectionStatuses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierSectionStatuses_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierSubmissionHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PreviousStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NewStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PerformedByRole = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PerformedByUserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierSubmissionHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierSubmissionHistory_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdminUsers_Email",
                table: "AdminUsers",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdminUsers_Username",
                table: "AdminUsers",
                column: "Username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierAddressInformation_SupplierId",
                table: "SupplierAddressInformation",
                column: "SupplierId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBankInformation_SupplierId",
                table: "SupplierBankInformation",
                column: "SupplierId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierBusinessProfiles_SupplierId",
                table: "SupplierBusinessProfiles",
                column: "SupplierId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierDeclarations_SupplierId",
                table: "SupplierDeclarations",
                column: "SupplierId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierDocuments_SupplierId_DocumentTypeCode",
                table: "SupplierDocuments",
                columns: new[] { "SupplierId", "DocumentTypeCode" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierEInvoiceInformation_SupplierId",
                table: "SupplierEInvoiceInformation",
                column: "SupplierId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierEnhancedVerification_SupplierId",
                table: "SupplierEnhancedVerification",
                column: "SupplierId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierHeaderInformation_SupplierId",
                table: "SupplierHeaderInformation",
                column: "SupplierId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierInternalVerifications_SupplierId",
                table: "SupplierInternalVerifications",
                column: "SupplierId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierInternalVerifications_UpdatedByAdminId",
                table: "SupplierInternalVerifications",
                column: "UpdatedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierLegalInformation_SupplierId",
                table: "SupplierLegalInformation",
                column: "SupplierId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierRepresentatives_SupplierId_RoleType",
                table: "SupplierRepresentatives",
                columns: new[] { "SupplierId", "RoleType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierRiskInformation_SupplierId",
                table: "SupplierRiskInformation",
                column: "SupplierId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_SupplierCode",
                table: "Suppliers",
                column: "SupplierCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierSectionStatuses_SupplierId_SectionCode",
                table: "SupplierSectionStatuses",
                columns: new[] { "SupplierId", "SectionCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierSubmissionHistory_SupplierId_CreatedAt",
                table: "SupplierSubmissionHistory",
                columns: new[] { "SupplierId", "CreatedAt" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Employees");

            migrationBuilder.DropTable(
                name: "SupplierAddressInformation");

            migrationBuilder.DropTable(
                name: "SupplierBankInformation");

            migrationBuilder.DropTable(
                name: "SupplierBusinessProfiles");

            migrationBuilder.DropTable(
                name: "SupplierDeclarations");

            migrationBuilder.DropTable(
                name: "SupplierDocuments");

            migrationBuilder.DropTable(
                name: "SupplierEInvoiceInformation");

            migrationBuilder.DropTable(
                name: "SupplierEnhancedVerification");

            migrationBuilder.DropTable(
                name: "SupplierHeaderInformation");

            migrationBuilder.DropTable(
                name: "SupplierInternalVerifications");

            migrationBuilder.DropTable(
                name: "SupplierLegalInformation");

            migrationBuilder.DropTable(
                name: "SupplierRepresentatives");

            migrationBuilder.DropTable(
                name: "SupplierRiskInformation");

            migrationBuilder.DropTable(
                name: "SupplierSectionStatuses");

            migrationBuilder.DropTable(
                name: "SupplierSubmissionHistory");

            migrationBuilder.DropTable(
                name: "AdminUsers");

            migrationBuilder.DropTable(
                name: "Suppliers");
        }
    }
}
