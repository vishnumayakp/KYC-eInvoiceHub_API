using KYC_eInvoiceHub.Business.DTOs.SupplierForm;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services.Sections;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace KYC_eInvoiceHub.Business.Services
{
    public interface IDocumentService
    {
        Task<SectionGResponseDto> GetSectionGAsync(int supplierId, CancellationToken cancellationToken = default);
        Task<DocumentMetadataDto> UploadDocumentAsync(int supplierId, string documentTypeCode, IFormFile file, CancellationToken cancellationToken = default);
        Task<bool> DeleteDocumentAsync(int supplierId, int documentId, CancellationToken cancellationToken = default);
        Task<FileStreamResultDto> DownloadDocumentAsync(int supplierId, int documentId, bool isAdmin = false, CancellationToken cancellationToken = default);

        Task<string> UploadSignatureAsync(int supplierId, IFormFile? file, string? base64Png, CancellationToken cancellationToken = default);
        Task<bool> DeleteSignatureAsync(int supplierId, CancellationToken cancellationToken = default);
        Task<FileStreamResultDto> DownloadSignatureAsync(int supplierId, bool isAdmin = false, CancellationToken cancellationToken = default);

        Task<string> UploadCompanyStampAsync(int supplierId, IFormFile file, CancellationToken cancellationToken = default);
        Task<bool> DeleteCompanyStampAsync(int supplierId, CancellationToken cancellationToken = default);
        Task<FileStreamResultDto> DownloadCompanyStampAsync(int supplierId, bool isAdmin = false, CancellationToken cancellationToken = default);

        Task RefreshSectionGStatusAsync(int supplierId, CancellationToken cancellationToken = default);
        Task RefreshSectionHStatusAsync(int supplierId, CancellationToken cancellationToken = default);
    }

    public class DocumentService : IDocumentService
    {
        private readonly AppDbContext _context;
        private readonly IFileStorageService _storageService;
        private readonly IDocumentRequirementService _requirementService;
        private readonly long _maxSizeBytes;
        private readonly string[] _allowedExtensions;

        public const bool RequireCompanyStamp = true;

        public DocumentService(
            AppDbContext context,
            IFileStorageService storageService,
            IDocumentRequirementService requirementService,
            IConfiguration configuration)
        {
            _context = context;
            _storageService = storageService;
            _requirementService = requirementService;

            var maxMb = configuration.GetValue<int>("FileUpload:MaxSizeMB", 5);
            _maxSizeBytes = maxMb * 1024L * 1024L;

            var extSection = configuration.GetSection("FileUpload:AllowedExtensions").Get<string[]>();
            _allowedExtensions = extSection ?? new[] { ".pdf", ".jpg", ".jpeg", ".png" };
        }

        private async Task CheckFormLockedAsync(int supplierId, CancellationToken cancellationToken)
        {
            var overallStatus = await _context.Suppliers
                .AsNoTracking()
                .Where(s => s.SupplierId == supplierId)
                .Select(s => s.OverallStatus)
                .FirstOrDefaultAsync(cancellationToken);

            if (overallStatus is OverallStatus.FormSubmitted or OverallStatus.UnderAdminReview or OverallStatus.Approved or OverallStatus.Rejected)
            {
                throw new FormLockedException();
            }
        }

        public async Task<SectionGResponseDto> GetSectionGAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            var reqMap = await _requirementService.EvaluateRequirementsAsync(supplierId, cancellationToken);

            var existingDocs = await _context.SupplierDocuments
                .AsNoTracking()
                .Where(d => d.SupplierId == supplierId)
                .ToListAsync(cancellationToken);

            var docDict = existingDocs.ToDictionary(d => d.DocumentTypeCode, StringComparer.OrdinalIgnoreCase);

            var items = new List<DocumentItemDto>();
            int requiredCount = 0;
            int uploadedRequiredCount = 0;

            foreach (var cat in DocumentCatalog.Items)
            {
                bool isReqNow = reqMap.TryGetValue(cat.Code, out var r) && r;
                if (isReqNow) requiredCount++;

                docDict.TryGetValue(cat.Code, out var doc);
                if (isReqNow && doc != null && doc.UploadStatus != UploadStatus.Rejected)
                {
                    uploadedRequiredCount++;
                }

                DocumentMetadataDto? meta = null;
                if (doc != null)
                {
                    meta = new DocumentMetadataDto
                    {
                        Id = doc.Id,
                        DocumentTypeCode = doc.DocumentTypeCode,
                        FileName = doc.FileName,
                        ContentType = doc.ContentType,
                        FileSizeBytes = doc.FileSizeBytes,
                        UploadStatus = doc.UploadStatus.ToString(),
                        UploadedAt = doc.UploadedAt
                    };
                }

                items.Add(new DocumentItemDto
                {
                    ItemNumber = cat.ItemNumber,
                    Code = cat.Code,
                    Title = cat.Title,
                    Hint = cat.Hint,
                    Requirement = cat.DefaultRequirement == RequirementStatus.Required ? "Required" : (isReqNow ? "Required" : "Conditional"),
                    IsRequiredNow = isReqNow,
                    Document = meta
                });
            }

            return new SectionGResponseDto
            {
                TotalItems = items.Count,
                RequiredCount = requiredCount,
                UploadedRequiredCount = uploadedRequiredCount,
                AllRequiredUploaded = requiredCount > 0 && uploadedRequiredCount >= requiredCount,
                Items = items
            };
        }

        public async Task<DocumentMetadataDto> UploadDocumentAsync(
            int supplierId,
            string documentTypeCode,
            IFormFile file,
            CancellationToken cancellationToken = default)
        {
            await CheckFormLockedAsync(supplierId, cancellationToken);

            var catalogItem = DocumentCatalog.GetByCode(documentTypeCode)
                ?? throw new ArgumentException($"Invalid document type code '{documentTypeCode}'.");

            if (file == null || file.Length == 0)
            {
                throw new ArgumentException("Uploaded file is empty.");
            }

            using var stream = file.OpenReadStream();
            var valResult = FileValidator.Validate(stream, file.FileName, file.ContentType, _maxSizeBytes, catalogItem.AcceptedExtensions);
            if (!valResult.IsValid)
            {
                throw new ArgumentException(valResult.ErrorMessage);
            }

            // Save file securely outside wwwroot
            var storageKey = await _storageService.SaveAsync(stream, supplierId, valResult.SanitizedFileName, cancellationToken);

            var existing = await _context.SupplierDocuments
                .FirstOrDefaultAsync(d => d.SupplierId == supplierId && d.DocumentTypeCode == catalogItem.Code, cancellationToken);

            string? oldKeyToDelete = null;
            var now = DateTime.UtcNow;

            if (existing != null)
            {
                oldKeyToDelete = existing.StoredFilePath;
                existing.FileName = valResult.SanitizedFileName;
                existing.StoredFilePath = storageKey;
                existing.ContentType = valResult.ContentType;
                existing.FileSizeBytes = file.Length;
                existing.UploadStatus = UploadStatus.Uploaded;
                existing.UploadedAt = now;
                existing.UpdatedAt = now;
            }
            else
            {
                existing = new SupplierDocument
                {
                    SupplierId = supplierId,
                    DocumentTypeCode = catalogItem.Code,
                    DocumentName = catalogItem.Title,
                    RequirementStatus = catalogItem.DefaultRequirement,
                    FileName = valResult.SanitizedFileName,
                    StoredFilePath = storageKey,
                    ContentType = valResult.ContentType,
                    FileSizeBytes = file.Length,
                    UploadStatus = UploadStatus.Uploaded,
                    UploadedAt = now,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _context.SupplierDocuments.Add(existing);
            }

            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplierId,
                Action = "DocumentUploaded",
                PreviousStatus = "Draft",
                NewStatus = "Draft",
                Remarks = catalogItem.Code,
                PerformedByRole = "Supplier",
                PerformedByUserId = supplierId,
                CreatedAt = now
            });

            await _context.SaveChangesAsync(cancellationToken);

            // Delete old file if replaced
            if (!string.IsNullOrWhiteSpace(oldKeyToDelete) && oldKeyToDelete != storageKey)
            {
                await _storageService.DeleteAsync(oldKeyToDelete, cancellationToken);
            }

            await RefreshSectionGStatusAsync(supplierId, cancellationToken);

            return new DocumentMetadataDto
            {
                Id = existing.Id,
                DocumentTypeCode = existing.DocumentTypeCode,
                FileName = existing.FileName,
                ContentType = existing.ContentType,
                FileSizeBytes = existing.FileSizeBytes,
                UploadStatus = existing.UploadStatus.ToString(),
                UploadedAt = existing.UploadedAt
            };
        }

        public async Task<bool> DeleteDocumentAsync(int supplierId, int documentId, CancellationToken cancellationToken = default)
        {
            await CheckFormLockedAsync(supplierId, cancellationToken);

            var doc = await _context.SupplierDocuments
                .FirstOrDefaultAsync(d => d.Id == documentId && d.SupplierId == supplierId, cancellationToken);

            if (doc == null)
            {
                return false;
            }

            var storageKey = doc.StoredFilePath;
            _context.SupplierDocuments.Remove(doc);

            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplierId,
                Action = "DocumentDeleted",
                PreviousStatus = "Draft",
                NewStatus = "Draft",
                Remarks = doc.DocumentTypeCode,
                PerformedByRole = "Supplier",
                PerformedByUserId = supplierId,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(storageKey))
            {
                await _storageService.DeleteAsync(storageKey, cancellationToken);
            }

            await RefreshSectionGStatusAsync(supplierId, cancellationToken);
            return true;
        }

        public async Task<FileStreamResultDto> DownloadDocumentAsync(int supplierId, int documentId, bool isAdmin = false, CancellationToken cancellationToken = default)
        {
            var query = _context.SupplierDocuments.AsNoTracking().Where(d => d.Id == documentId);
            if (!isAdmin)
            {
                query = query.Where(d => d.SupplierId == supplierId);
            }

            var doc = await query.FirstOrDefaultAsync(cancellationToken);
            if (doc == null || string.IsNullOrWhiteSpace(doc.StoredFilePath))
            {
                throw new KeyNotFoundException("Document not found.");
            }

            var stream = await _storageService.OpenReadAsync(doc.StoredFilePath, cancellationToken);
            return new FileStreamResultDto
            {
                Stream = stream,
                ContentType = doc.ContentType,
                FileName = doc.FileName
            };
        }

        public async Task<string> UploadSignatureAsync(int supplierId, IFormFile? file, string? base64Png, CancellationToken cancellationToken = default)
        {
            await CheckFormLockedAsync(supplierId, cancellationToken);

            Stream stream;
            string fileName;
            string? clientContentType;

            if (file != null && file.Length > 0)
            {
                stream = file.OpenReadStream();
                fileName = file.FileName;
                clientContentType = file.ContentType;
            }
            else if (!string.IsNullOrWhiteSpace(base64Png))
            {
                var cleanBase64 = base64Png;
                if (cleanBase64.Contains(","))
                {
                    cleanBase64 = cleanBase64.Substring(cleanBase64.IndexOf(",") + 1);
                }
                var bytes = Convert.FromBase64String(cleanBase64);
                stream = new MemoryStream(bytes);
                fileName = "signature.png";
                clientContentType = "image/png";
            }
            else
            {
                throw new ArgumentException("No signature file or base64 data provided.");
            }

            using (stream)
            {
                var valResult = FileValidator.Validate(stream, fileName, clientContentType, _maxSizeBytes, new[] { ".png", ".jpg", ".jpeg" });
                if (!valResult.IsValid)
                {
                    throw new ArgumentException(valResult.ErrorMessage);
                }

                var storageKey = await _storageService.SaveAsync(stream, supplierId, "signature" + valResult.Extension, cancellationToken);

                var declaration = await _context.SupplierDeclarations.FirstOrDefaultAsync(d => d.SupplierId == supplierId, cancellationToken);
                string? oldPath = null;
                var now = DateTime.UtcNow;

                if (declaration == null)
                {
                    declaration = new SupplierDeclaration
                    {
                        SupplierId = supplierId,
                        SignatureFilePath = storageKey,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _context.SupplierDeclarations.Add(declaration);
                }
                else
                {
                    oldPath = declaration.SignatureFilePath;
                    declaration.SignatureFilePath = storageKey;
                    declaration.UpdatedAt = now;
                }

                _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
                {
                    SupplierId = supplierId,
                    Action = "SignatureUploaded",
                    PreviousStatus = "Draft",
                    NewStatus = "Draft",
                    Remarks = "Signature",
                    PerformedByRole = "Supplier",
                    PerformedByUserId = supplierId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync(cancellationToken);

                if (!string.IsNullOrWhiteSpace(oldPath) && oldPath != storageKey)
                {
                    await _storageService.DeleteAsync(oldPath, cancellationToken);
                }

                await RefreshSectionHStatusAsync(supplierId, cancellationToken);
                return storageKey;
            }
        }

        public async Task<bool> DeleteSignatureAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            await CheckFormLockedAsync(supplierId, cancellationToken);

            var decl = await _context.SupplierDeclarations.FirstOrDefaultAsync(d => d.SupplierId == supplierId, cancellationToken);
            if (decl == null || string.IsNullOrWhiteSpace(decl.SignatureFilePath))
            {
                return false;
            }

            var oldPath = decl.SignatureFilePath;
            decl.SignatureFilePath = string.Empty;
            decl.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            await _storageService.DeleteAsync(oldPath, cancellationToken);
            await RefreshSectionHStatusAsync(supplierId, cancellationToken);
            return true;
        }

        public async Task<FileStreamResultDto> DownloadSignatureAsync(int supplierId, bool isAdmin = false, CancellationToken cancellationToken = default)
        {
            var query = _context.SupplierDeclarations.AsNoTracking().Where(d => d.SupplierId == supplierId);
            var decl = await query.FirstOrDefaultAsync(cancellationToken);
            if (decl == null || string.IsNullOrWhiteSpace(decl.SignatureFilePath))
            {
                throw new KeyNotFoundException("Signature not found.");
            }

            var stream = await _storageService.OpenReadAsync(decl.SignatureFilePath, cancellationToken);
            var ext = Path.GetExtension(decl.SignatureFilePath).ToLowerInvariant();
            var contentType = ext == ".png" ? "image/png" : "image/jpeg";

            return new FileStreamResultDto
            {
                Stream = stream,
                ContentType = contentType,
                FileName = $"signature_{supplierId}{ext}"
            };
        }

        public async Task<string> UploadCompanyStampAsync(int supplierId, IFormFile file, CancellationToken cancellationToken = default)
        {
            await CheckFormLockedAsync(supplierId, cancellationToken);

            if (file == null || file.Length == 0)
            {
                throw new ArgumentException("Uploaded stamp file is empty.");
            }

            using var stream = file.OpenReadStream();
            var valResult = FileValidator.Validate(stream, file.FileName, file.ContentType, _maxSizeBytes, new[] { ".png", ".jpg", ".jpeg", ".pdf" });
            if (!valResult.IsValid)
            {
                throw new ArgumentException(valResult.ErrorMessage);
            }

            var storageKey = await _storageService.SaveAsync(stream, supplierId, "company_stamp" + valResult.Extension, cancellationToken);

            var declaration = await _context.SupplierDeclarations.FirstOrDefaultAsync(d => d.SupplierId == supplierId, cancellationToken);
            string? oldPath = null;
            var now = DateTime.UtcNow;

            if (declaration == null)
            {
                declaration = new SupplierDeclaration
                {
                    SupplierId = supplierId,
                    CompanyStampFilePath = storageKey,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _context.SupplierDeclarations.Add(declaration);
            }
            else
            {
                oldPath = declaration.CompanyStampFilePath;
                declaration.CompanyStampFilePath = storageKey;
                declaration.UpdatedAt = now;
            }

            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplierId,
                Action = "StampUploaded",
                PreviousStatus = "Draft",
                NewStatus = "Draft",
                Remarks = "CompanyStamp",
                PerformedByRole = "Supplier",
                PerformedByUserId = supplierId,
                CreatedAt = now
            });

            await _context.SaveChangesAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(oldPath) && oldPath != storageKey)
            {
                await _storageService.DeleteAsync(oldPath, cancellationToken);
            }

            await RefreshSectionHStatusAsync(supplierId, cancellationToken);
            return storageKey;
        }

        public async Task<bool> DeleteCompanyStampAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            await CheckFormLockedAsync(supplierId, cancellationToken);

            var decl = await _context.SupplierDeclarations.FirstOrDefaultAsync(d => d.SupplierId == supplierId, cancellationToken);
            if (decl == null || string.IsNullOrWhiteSpace(decl.CompanyStampFilePath))
            {
                return false;
            }

            var oldPath = decl.CompanyStampFilePath;
            decl.CompanyStampFilePath = string.Empty;
            decl.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            await _storageService.DeleteAsync(oldPath, cancellationToken);
            await RefreshSectionHStatusAsync(supplierId, cancellationToken);
            return true;
        }

        public async Task<FileStreamResultDto> DownloadCompanyStampAsync(int supplierId, bool isAdmin = false, CancellationToken cancellationToken = default)
        {
            var query = _context.SupplierDeclarations.AsNoTracking().Where(d => d.SupplierId == supplierId);
            var decl = await query.FirstOrDefaultAsync(cancellationToken);
            if (decl == null || string.IsNullOrWhiteSpace(decl.CompanyStampFilePath))
            {
                throw new KeyNotFoundException("Company stamp not found.");
            }

            var stream = await _storageService.OpenReadAsync(decl.CompanyStampFilePath, cancellationToken);
            var ext = Path.GetExtension(decl.CompanyStampFilePath).ToLowerInvariant();
            var contentType = ext == ".pdf" ? "application/pdf" : (ext == ".png" ? "image/png" : "image/jpeg");

            return new FileStreamResultDto
            {
                Stream = stream,
                ContentType = contentType,
                FileName = $"company_stamp_{supplierId}{ext}"
            };
        }

        public async Task RefreshSectionGStatusAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            var g = await GetSectionGAsync(supplierId, cancellationToken);
            var targetStatus = g.AllRequiredUploaded ? SectionStatus.Completed : (g.Items.Any(i => i.Document != null) ? SectionStatus.Saved : SectionStatus.NotStarted);

            var sectionStatus = await _context.SupplierSectionStatuses
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId && s.SectionCode == SectionCode.G, cancellationToken);

            var now = DateTime.UtcNow;
            if (sectionStatus == null)
            {
                _context.SupplierSectionStatuses.Add(new SupplierSectionStatus
                {
                    SupplierId = supplierId,
                    SectionCode = SectionCode.G,
                    Status = targetStatus,
                    LastSavedAt = targetStatus == SectionStatus.NotStarted ? null : now
                });
            }
            else
            {
                sectionStatus.Status = targetStatus;
                if (targetStatus != SectionStatus.NotStarted)
                {
                    sectionStatus.LastSavedAt = now;
                }
            }

            await _context.SaveChangesAsync(cancellationToken);
        }

        public async Task RefreshSectionHStatusAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            var decl = await _context.SupplierDeclarations
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.SupplierId == supplierId, cancellationToken);

            var sectionStatus = await _context.SupplierSectionStatuses
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId && s.SectionCode == SectionCode.H, cancellationToken);

            if (decl == null) return;

            bool textValid = decl.ConfirmTrueAccurate &&
                             decl.UndertakeNotifyChanges &&
                             decl.UnderstandComplianceUse &&
                             !string.IsNullOrWhiteSpace(decl.AuthorisedSignatoryName) &&
                             !string.IsNullOrWhiteSpace(decl.Designation);

            bool filesValid = !string.IsNullOrWhiteSpace(decl.SignatureFilePath) &&
                              (!RequireCompanyStamp || !string.IsNullOrWhiteSpace(decl.CompanyStampFilePath));

            var targetStatus = (textValid && filesValid) ? SectionStatus.Completed : SectionStatus.Saved;

            var now = DateTime.UtcNow;
            if (sectionStatus == null)
            {
                _context.SupplierSectionStatuses.Add(new SupplierSectionStatus
                {
                    SupplierId = supplierId,
                    SectionCode = SectionCode.H,
                    Status = targetStatus,
                    LastSavedAt = now
                });
            }
            else
            {
                sectionStatus.Status = targetStatus;
                sectionStatus.LastSavedAt = now;
            }

            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
