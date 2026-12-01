IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [AdminUsers] (
        [AdminUserId] int NOT NULL IDENTITY,
        [Username] nvarchar(100) NOT NULL,
        [Email] nvarchar(200) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [FullName] nvarchar(200) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AdminUsers] PRIMARY KEY ([AdminUserId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [Employees] (
        [EmployeeId] int NOT NULL IDENTITY,
        [FirstName] nvarchar(max) NOT NULL,
        [LastName] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [Department] nvarchar(max) NOT NULL,
        [Salary] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2 NOT NULL,
        CONSTRAINT [PK_Employees] PRIMARY KEY ([EmployeeId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [Suppliers] (
        [SupplierId] int NOT NULL IDENTITY,
        [SupplierCode] nvarchar(100) NOT NULL,
        [Username] nvarchar(150) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [IsDefaultPassword] bit NOT NULL DEFAULT CAST(1 AS bit),
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [OverallStatus] nvarchar(50) NOT NULL DEFAULT N'Draft',
        [SubmittedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Suppliers] PRIMARY KEY ([SupplierId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierAddressInformation] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [RegisteredAddress] nvarchar(500) NOT NULL,
        [ActualPlaceOfBusiness] nvarchar(500) NOT NULL,
        [AddressLine1] nvarchar(250) NOT NULL,
        [AddressLine2] nvarchar(250) NULL,
        [City] nvarchar(100) NOT NULL,
        [EmirateStateProvince] nvarchar(100) NOT NULL,
        [Country] nvarchar(100) NOT NULL,
        [PostalCode] nvarchar(20) NULL,
        [POBox] nvarchar(20) NULL,
        [IsActualSameAsRegistered] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierAddressInformation] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierAddressInformation_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierBankInformation] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [BankName] nvarchar(200) NOT NULL,
        [BankCountry] nvarchar(100) NOT NULL,
        [AccountHolderName] nvarchar(250) NOT NULL,
        [IBAN] nvarchar(34) NOT NULL,
        [AccountNumber] nvarchar(50) NULL,
        [SwiftBic] nvarchar(11) NOT NULL,
        [Currency] nvarchar(10) NOT NULL,
        [BelongsToSupplierForBusiness] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierBankInformation] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierBankInformation_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierBusinessProfiles] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [NatureOfBusiness] nvarchar(500) NOT NULL,
        [MainProductsServices] nvarchar(500) NOT NULL,
        [MainBusinessActivities] nvarchar(500) NOT NULL,
        [ExpectedAnnualTransactionValue] decimal(18,2) NOT NULL,
        [ExpectedTransactionFrequency] nvarchar(100) NOT NULL,
        [CurrencyNormallyUsed] nvarchar(10) NOT NULL,
        [MainCountriesOfOperation] nvarchar(300) NOT NULL,
        [ActsAsIntermediary] bit NOT NULL,
        [IntermediaryCommercialReason] nvarchar(1000) NULL,
        [UsesThirdPartyPaymentAccounts] bit NOT NULL,
        [ThirdPartyPaymentExplanation] nvarchar(1000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierBusinessProfiles] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierBusinessProfiles_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierDeclarations] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [ConfirmTrueAccurate] bit NOT NULL,
        [UndertakeNotifyChanges] bit NOT NULL,
        [UnderstandComplianceUse] bit NOT NULL,
        [AuthorisedSignatoryName] nvarchar(200) NOT NULL,
        [Designation] nvarchar(150) NOT NULL,
        [SignatureFilePath] nvarchar(500) NOT NULL,
        [DeclarationDate] date NOT NULL,
        [CompanyStampFilePath] nvarchar(500) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierDeclarations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierDeclarations_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierDocuments] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [DocumentTypeCode] nvarchar(50) NOT NULL,
        [DocumentName] nvarchar(200) NOT NULL,
        [RequirementStatus] nvarchar(20) NOT NULL,
        [FileName] nvarchar(255) NOT NULL,
        [StoredFilePath] nvarchar(500) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [FileSizeBytes] bigint NOT NULL,
        [UploadStatus] nvarchar(20) NOT NULL DEFAULT N'Pending',
        [UploadedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierDocuments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierDocuments_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierEInvoiceInformation] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [SupplierLegalNameForEInvoicing] nvarchar(250) NOT NULL,
        [SellerTaxIdentifierTrn] nvarchar(50) NULL,
        [SellerElectronicAddress] nvarchar(200) NULL,
        [ElectronicAddressSchemeId] nvarchar(50) NULL,
        [LegalRegistrationIdentifier] nvarchar(100) NOT NULL,
        [LegalRegistrationIdentifierType] nvarchar(100) NOT NULL,
        [CountryCode] nvarchar(10) NOT NULL,
        [EmirateSubdivisionCode] nvarchar(20) NULL,
        [PreferredEInvoicingContactEmail] nvarchar(200) NOT NULL,
        [ErpAccountingSystemUsed] nvarchar(150) NULL,
        [EInvoicingServiceProvider] nvarchar(200) NULL,
        [IsPeppolIdAvailable] bit NOT NULL,
        [PeppolIdEndpointDetails] nvarchar(250) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierEInvoiceInformation] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierEInvoiceInformation_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierEnhancedVerification] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [Threshold375kMet] nvarchar(30) NOT NULL,
        [UaeBankConfirmationAttached] nvarchar(30) NOT NULL,
        [PublicWebsiteAvailable] nvarchar(30) NOT NULL,
        [ClientReferencesAvailable] nvarchar(30) NOT NULL,
        [PublicInfoReviewed] nvarchar(30) NOT NULL,
        [AdverseInfoIdentified] nvarchar(30) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierEnhancedVerification] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierEnhancedVerification_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierHeaderInformation] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [SupplierName] nvarchar(200) NULL,
        [DateSubmitted] datetime2 NULL,
        [RecipientCustomer] nvarchar(200) NULL,
        [SupplierReferenceCode] nvarchar(100) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierHeaderInformation] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierHeaderInformation_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierInternalVerifications] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [SupplierCategory] nvarchar(100) NULL,
        [StandardVerificationCompleted] bit NOT NULL,
        [EnhancedVerificationRequired] bit NOT NULL,
        [TradeLicenceVerified] bit NOT NULL,
        [TrnVerified] nvarchar(10) NOT NULL,
        [AddressVerified] bit NOT NULL,
        [AuthorisedRepresentativeVerified] bit NOT NULL,
        [BankDetailsVerified] bit NOT NULL,
        [SupportingDocumentsComplete] bit NOT NULL,
        [PublicSourceReviewCompleted] nvarchar(10) NOT NULL,
        [SupplierApproved] bit NOT NULL,
        [AdditionalInformationRequired] bit NOT NULL,
        [AdditionalInformationDetails] nvarchar(2000) NULL,
        [ReferredForTaxComplianceReview] bit NOT NULL,
        [PreparedBy] nvarchar(150) NULL,
        [ReviewedBy] nvarchar(150) NULL,
        [ApprovedBy] nvarchar(150) NULL,
        [ReviewDate] date NULL,
        [NextReviewDate] date NULL,
        [UpdatedByAdminId] int NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierInternalVerifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierInternalVerifications_AdminUsers_UpdatedByAdminId] FOREIGN KEY ([UpdatedByAdminId]) REFERENCES [AdminUsers] ([AdminUserId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SupplierInternalVerifications_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierLegalInformation] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [LegalName] nvarchar(250) NOT NULL,
        [TradingName] nvarchar(250) NULL,
        [LegalForm] nvarchar(100) NOT NULL,
        [CountryOfIncorporation] nvarchar(100) NOT NULL,
        [TradeLicenceNumber] nvarchar(100) NOT NULL,
        [LicenceIssuingAuthority] nvarchar(200) NOT NULL,
        [LicenceIssueDate] date NOT NULL,
        [LicenceExpiryDate] date NOT NULL,
        [CertificateOfIncorporationNumber] nvarchar(100) NULL,
        [CorporateTaxNumber] nvarchar(100) NOT NULL,
        [IsVatRegistered] bit NOT NULL,
        [VatRegistrationNumber] nvarchar(50) NULL,
        [Website] nvarchar(250) NOT NULL,
        [MainTelephoneNumber] nvarchar(30) NOT NULL,
        [GeneralEmailAddress] nvarchar(200) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierLegalInformation] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierLegalInformation_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierRepresentatives] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [RoleType] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NULL,
        [Email] nvarchar(200) NULL,
        [Phone] nvarchar(30) NULL,
        [IsMandatory] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierRepresentatives] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierRepresentatives_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierRiskInformation] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [IsActualPlaceCompatible] bit NOT NULL,
        [ActualPlaceCompatibleDetails] nvarchar(1000) NULL,
        [CanBeVerified] bit NOT NULL,
        [CanBeVerifiedDetails] nvarchar(1000) NULL,
        [ChangedAddressMoreThanTwice] bit NOT NULL,
        [ChangedAddressDetails] nvarchar(1000) NULL,
        [ChangedKeyEmployeesMoreThanTwice] bit NOT NULL,
        [ChangedKeyEmployeesDetails] nvarchar(1000) NULL,
        [DisproportionateTransactions] bit NOT NULL,
        [DisproportionateTransactionsDetails] nvarchar(1000) NULL,
        [CommercialExplanation] nvarchar(2000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierRiskInformation] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierRiskInformation_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierSectionStatuses] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [SectionCode] nvarchar(20) NOT NULL,
        [Status] nvarchar(20) NOT NULL DEFAULT N'NotStarted',
        [LastSavedAt] datetime2 NULL,
        CONSTRAINT [PK_SupplierSectionStatuses] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierSectionStatuses_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE TABLE [SupplierSubmissionHistory] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [Action] nvarchar(100) NOT NULL,
        [PreviousStatus] nvarchar(50) NOT NULL,
        [NewStatus] nvarchar(50) NOT NULL,
        [Remarks] nvarchar(2000) NULL,
        [PerformedByRole] nvarchar(30) NOT NULL,
        [PerformedByUserId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierSubmissionHistory] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierSubmissionHistory_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AdminUsers_Email] ON [AdminUsers] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AdminUsers_Username] ON [AdminUsers] ([Username]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierAddressInformation_SupplierId] ON [SupplierAddressInformation] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierBankInformation_SupplierId] ON [SupplierBankInformation] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierBusinessProfiles_SupplierId] ON [SupplierBusinessProfiles] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierDeclarations_SupplierId] ON [SupplierDeclarations] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SupplierDocuments_SupplierId_DocumentTypeCode] ON [SupplierDocuments] ([SupplierId], [DocumentTypeCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierEInvoiceInformation_SupplierId] ON [SupplierEInvoiceInformation] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierEnhancedVerification_SupplierId] ON [SupplierEnhancedVerification] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierHeaderInformation_SupplierId] ON [SupplierHeaderInformation] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierInternalVerifications_SupplierId] ON [SupplierInternalVerifications] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SupplierInternalVerifications_UpdatedByAdminId] ON [SupplierInternalVerifications] ([UpdatedByAdminId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierLegalInformation_SupplierId] ON [SupplierLegalInformation] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierRepresentatives_SupplierId_RoleType] ON [SupplierRepresentatives] ([SupplierId], [RoleType]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierRiskInformation_SupplierId] ON [SupplierRiskInformation] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Suppliers_SupplierCode] ON [Suppliers] ([SupplierCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierSectionStatuses_SupplierId_SectionCode] ON [SupplierSectionStatuses] ([SupplierId], [SectionCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SupplierSubmissionHistory_SupplierId_CreatedAt] ON [SupplierSubmissionHistory] ([SupplierId], [CreatedAt] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127054255_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127054255_InitialCreate', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127091337_AddSupplierCredentialFields'
)
BEGIN
    ALTER TABLE [Suppliers] ADD [CreatedByAdminId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127091337_AddSupplierCredentialFields'
)
BEGIN
    ALTER TABLE [Suppliers] ADD [CredentialsEmailStatus] nvarchar(50) NOT NULL DEFAULT N'NotProvided';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127091337_AddSupplierCredentialFields'
)
BEGIN
    ALTER TABLE [Suppliers] ADD [Email] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127091337_AddSupplierCredentialFields'
)
BEGIN
    ALTER TABLE [Suppliers] ADD [LastLoginAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127091337_AddSupplierCredentialFields'
)
BEGIN
    ALTER TABLE [Suppliers] ADD [TempPasswordExpiresAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127091337_AddSupplierCredentialFields'
)
BEGIN
    CREATE INDEX [IX_Suppliers_CreatedByAdminId] ON [Suppliers] ([CreatedByAdminId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127091337_AddSupplierCredentialFields'
)
BEGIN
    ALTER TABLE [Suppliers] ADD CONSTRAINT [FK_Suppliers_AdminUsers_CreatedByAdminId] FOREIGN KEY ([CreatedByAdminId]) REFERENCES [AdminUsers] ([AdminUserId]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127091337_AddSupplierCredentialFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127091337_AddSupplierCredentialFields', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128055817_AddSupplierAuthFields'
)
BEGIN
    ALTER TABLE [Suppliers] ADD [FailedLoginCount] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128055817_AddSupplierAuthFields'
)
BEGIN
    ALTER TABLE [Suppliers] ADD [LockoutEnd] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128055817_AddSupplierAuthFields'
)
BEGIN
    ALTER TABLE [Suppliers] ADD [PasswordChangedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128055817_AddSupplierAuthFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261128055817_AddSupplierAuthFields', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    ALTER TABLE [SupplierInternalVerifications] ADD [RejectionReason] nvarchar(1000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    ALTER TABLE [SupplierInternalVerifications] ADD [ReviewStartedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    ALTER TABLE [SupplierInternalVerifications] ADD [ReviewedByAdminId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    ALTER TABLE [SupplierInternalVerifications] ADD [RowVersion] rowversion NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    ALTER TABLE [SupplierDocuments] ADD [ReviewNote] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    CREATE TABLE [SupplierSubmissionSnapshots] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [Version] int NOT NULL,
        [SubmissionReference] nvarchar(100) NOT NULL,
        [SubmittedAt] datetime2 NOT NULL,
        [DataJson] nvarchar(max) NOT NULL,
        [DataHash] nvarchar(64) NOT NULL,
        CONSTRAINT [PK_SupplierSubmissionSnapshots] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierSubmissionSnapshots_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    CREATE INDEX [IX_SupplierInternalVerifications_ReviewedByAdminId] ON [SupplierInternalVerifications] ([ReviewedByAdminId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierSubmissionSnapshots_SubmissionReference] ON [SupplierSubmissionSnapshots] ([SubmissionReference]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierSubmissionSnapshots_SupplierId_Version] ON [SupplierSubmissionSnapshots] ([SupplierId], [Version]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    ALTER TABLE [SupplierInternalVerifications] ADD CONSTRAINT [FK_SupplierInternalVerifications_AdminUsers_ReviewedByAdminId] FOREIGN KEY ([ReviewedByAdminId]) REFERENCES [AdminUsers] ([AdminUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201062338_AddSubmissionSnapshotsAndAdminVerificationColumns', N'9.0.0');
END;

COMMIT;
GO

