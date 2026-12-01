using ClosedXML.Excel;
using KYC_eInvoiceHub.Business.Common;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

namespace KYC_eInvoiceHub.Business.Services
{
    public class SupplierAccountService : ISupplierAccountService
    {
        private readonly AppDbContext _context;
        private readonly IEmailService _emailService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<SupplierAccountService> _logger;

        private static readonly string[] SectionCodes =
        {
            SectionCode.HEADER,
            SectionCode.A1,
            SectionCode.A2,
            SectionCode.A3,
            SectionCode.B,
            SectionCode.C,
            SectionCode.D,
            SectionCode.E,
            SectionCode.F,
            SectionCode.G,
            SectionCode.H
        };

        private static readonly Regex EmailRegex = new(
            @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public SupplierAccountService(
            AppDbContext context,
            IEmailService emailService,
            IConfiguration configuration,
            ILogger<SupplierAccountService> logger)
        {
            _context = context;
            _emailService = emailService;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<CreatedCredentialsDto> CreateAsync(string code, string username, string? email, int? adminId = null)
        {
            var sanitizedCode = SanitizeFormulaChars(code?.Trim() ?? string.Empty);
            var sanitizedUsername = SanitizeFormulaChars(username?.Trim() ?? string.Empty);
            var sanitizedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();

            if (string.IsNullOrWhiteSpace(sanitizedCode))
                throw new ArgumentException("Supplier ID / Code is required.", nameof(code));

            if (sanitizedCode.Length > 100)
                throw new ArgumentException("Supplier ID cannot exceed 100 characters.", nameof(code));

            if (string.IsNullOrWhiteSpace(sanitizedUsername))
                throw new ArgumentException("Username is required.", nameof(username));

            if (sanitizedUsername.Length > 150)
                throw new ArgumentException("Username cannot exceed 150 characters.", nameof(username));

            if (!string.IsNullOrWhiteSpace(sanitizedEmail))
            {
                if (sanitizedEmail.Length > 200 || !EmailRegex.IsMatch(sanitizedEmail))
                    throw new ArgumentException("Invalid email format.", nameof(email));
            }

            // Case-insensitive uniqueness check for SupplierCode
            var codeLower = sanitizedCode.ToLower();
            var exists = await _context.Suppliers.AnyAsync(s => s.SupplierCode.ToLower() == codeLower);
            if (exists)
            {
                throw new InvalidOperationException($"Supplier ID '{sanitizedCode}' already exists.");
            }

            int expiryDays = _configuration.GetValue<int?>("SupplierPortal:TempPasswordExpiryDays") ?? 7;
            var tempPassword = PasswordGenerator.GenerateTemporaryPassword(8);
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword, 11);

            var supplier = new Supplier
            {
                SupplierCode = sanitizedCode,
                Username = sanitizedUsername,
                Email = sanitizedEmail,
                PasswordHash = passwordHash,
                IsDefaultPassword = true,
                IsActive = true,
                OverallStatus = OverallStatus.Draft,
                TempPasswordExpiresAt = DateTime.UtcNow.AddDays(expiryDays),
                CreatedByAdminId = adminId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            // Section Statuses
            foreach (var sc in SectionCodes)
            {
                supplier.SectionStatuses.Add(new SupplierSectionStatus
                {
                    SectionCode = sc,
                    Status = SectionStatus.NotStarted
                });
            }

            // Submission History
            supplier.SubmissionHistory.Add(new SupplierSubmissionHistory
            {
                Action = "AccountCreated",
                PreviousStatus = string.Empty,
                NewStatus = OverallStatus.Draft.ToString(),
                Remarks = "Supplier account created by admin",
                PerformedByRole = "Admin",
                PerformedByUserId = adminId ?? 1,
                CreatedAt = DateTime.UtcNow
            });

            // Dispatch Email if email provided (Failure does NOT fail creation)
            if (!string.IsNullOrWhiteSpace(sanitizedEmail))
            {
                var emailSent = await _emailService.SendCredentialsEmailAsync(sanitizedEmail, sanitizedCode, tempPassword);
                supplier.CredentialsEmailStatus = emailSent ? CredentialsEmailStatus.Sent : CredentialsEmailStatus.Failed;
            }
            else
            {
                supplier.CredentialsEmailStatus = CredentialsEmailStatus.NotProvided;
            }

            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();

            return new CreatedCredentialsDto
            {
                SupplierCode = supplier.SupplierCode,
                Username = supplier.Username,
                Email = supplier.Email,
                TemporaryPassword = tempPassword,
                EmailStatus = supplier.CredentialsEmailStatus.ToString()
            };
        }

        public async Task<CreatedCredentialsDto> ResetPasswordAsync(int supplierId, int? adminId = null)
        {
            var supplier = await _context.Suppliers.FirstOrDefaultAsync(s => s.SupplierId == supplierId);
            if (supplier == null)
                throw new KeyNotFoundException($"Supplier with ID {supplierId} was not found.");

            int expiryDays = _configuration.GetValue<int?>("SupplierPortal:TempPasswordExpiryDays") ?? 7;
            var tempPassword = PasswordGenerator.GenerateTemporaryPassword(8);
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword, 11);

            supplier.PasswordHash = passwordHash;
            supplier.IsDefaultPassword = true;
            supplier.FailedLoginCount = 0;
            supplier.LockoutEnd = null;
            supplier.TempPasswordExpiresAt = DateTime.UtcNow.AddDays(expiryDays);
            supplier.UpdatedAt = DateTime.UtcNow;

            if (!string.IsNullOrWhiteSpace(supplier.Email))
            {
                var emailSent = await _emailService.SendCredentialsEmailAsync(supplier.Email, supplier.SupplierCode, tempPassword);
                supplier.CredentialsEmailStatus = emailSent ? CredentialsEmailStatus.Sent : CredentialsEmailStatus.Failed;
            }

            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplier.SupplierId,
                Action = "PasswordReset",
                PreviousStatus = supplier.OverallStatus.ToString(),
                NewStatus = supplier.OverallStatus.ToString(),
                Remarks = "Temporary password reset by admin",
                PerformedByRole = "Admin",
                PerformedByUserId = adminId ?? 1,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            return new CreatedCredentialsDto
            {
                SupplierCode = supplier.SupplierCode,
                Username = supplier.Username,
                Email = supplier.Email,
                TemporaryPassword = tempPassword,
                EmailStatus = supplier.CredentialsEmailStatus.ToString()
            };
        }

        public async Task<CreatedCredentialsDto> ResendCredentialsAsync(int supplierId, int? adminId = null)
        {
            var supplier = await _context.Suppliers.FirstOrDefaultAsync(s => s.SupplierId == supplierId);
            if (supplier == null)
                throw new KeyNotFoundException($"Supplier with ID {supplierId} was not found.");

            if (supplier.LastLoginAt != null)
                throw new InvalidOperationException("Supplier has already logged in. Please use Reset Password instead.");

            int expiryDays = _configuration.GetValue<int?>("SupplierPortal:TempPasswordExpiryDays") ?? 7;
            var tempPassword = PasswordGenerator.GenerateTemporaryPassword(8);
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword, 11);

            supplier.PasswordHash = passwordHash;
            supplier.IsDefaultPassword = true;
            supplier.FailedLoginCount = 0;
            supplier.LockoutEnd = null;
            supplier.TempPasswordExpiresAt = DateTime.UtcNow.AddDays(expiryDays);
            supplier.UpdatedAt = DateTime.UtcNow;

            if (!string.IsNullOrWhiteSpace(supplier.Email))
            {
                var emailSent = await _emailService.SendCredentialsEmailAsync(supplier.Email, supplier.SupplierCode, tempPassword);
                supplier.CredentialsEmailStatus = emailSent ? CredentialsEmailStatus.Sent : CredentialsEmailStatus.Failed;
            }

            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplier.SupplierId,
                Action = "CredentialsResent",
                PreviousStatus = supplier.OverallStatus.ToString(),
                NewStatus = supplier.OverallStatus.ToString(),
                Remarks = "Credentials regenerated and resent by admin",
                PerformedByRole = "Admin",
                PerformedByUserId = adminId ?? 1,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            return new CreatedCredentialsDto
            {
                SupplierCode = supplier.SupplierCode,
                Username = supplier.Username,
                Email = supplier.Email,
                TemporaryPassword = tempPassword,
                EmailStatus = supplier.CredentialsEmailStatus.ToString()
            };
        }

        public async Task<SupplierPagedResultDto> GetPagedAsync(int page, int pageSize, string? search, string? status, bool? isActive, bool? neverLoggedIn)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            var query = _context.Suppliers.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var trimmed = search.Trim().ToLower();
                query = query.Where(s => s.SupplierCode.ToLower().Contains(trimmed) ||
                                         s.Username.ToLower().Contains(trimmed) ||
                                         (s.Email != null && s.Email.ToLower().Contains(trimmed)));
            }

            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<OverallStatus>(status, true, out var parsedStatus))
            {
                query = query.Where(s => s.OverallStatus == parsedStatus);
            }

            if (isActive.HasValue)
            {
                query = query.Where(s => s.IsActive == isActive.Value);
            }

            if (neverLoggedIn.HasValue && neverLoggedIn.Value)
            {
                query = query.Where(s => s.LastLoginAt == null);
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(s => s.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(s => new SupplierListItemDto
                {
                    SupplierId = s.SupplierId,
                    SupplierCode = s.SupplierCode,
                    Username = s.Username,
                    Email = s.Email,
                    OverallStatus = s.OverallStatus.ToString(),
                    CredentialsEmailStatus = s.CredentialsEmailStatus.ToString(),
                    IsActive = s.IsActive,
                    IsDefaultPassword = s.IsDefaultPassword,
                    LastLoginAt = s.LastLoginAt,
                    CreatedAt = s.CreatedAt
                })
                .ToListAsync();

            return new SupplierPagedResultDto
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<SupplierDetailDto?> GetByIdAsync(int id)
        {
            var supplier = await _context.Suppliers
                .AsNoTracking()
                .Include(s => s.CreatedByAdmin)
                .FirstOrDefaultAsync(s => s.SupplierId == id);

            if (supplier == null) return null;

            return new SupplierDetailDto
            {
                SupplierId = supplier.SupplierId,
                SupplierCode = supplier.SupplierCode,
                Username = supplier.Username,
                Email = supplier.Email,
                OverallStatus = supplier.OverallStatus.ToString(),
                CredentialsEmailStatus = supplier.CredentialsEmailStatus.ToString(),
                IsActive = supplier.IsActive,
                IsDefaultPassword = supplier.IsDefaultPassword,
                LastLoginAt = supplier.LastLoginAt,
                TempPasswordExpiresAt = supplier.TempPasswordExpiresAt,
                CreatedAt = supplier.CreatedAt,
                UpdatedAt = supplier.UpdatedAt,
                CreatedByAdminId = supplier.CreatedByAdminId,
                CreatedByAdminUsername = supplier.CreatedByAdmin?.Username
            };
        }

        public async Task<SupplierDetailDto?> UpdateAsync(int id, UpdateSupplierRequestDto dto, int? adminId = null)
        {
            var supplier = await _context.Suppliers
                .Include(s => s.CreatedByAdmin)
                .FirstOrDefaultAsync(s => s.SupplierId == id);

            if (supplier == null) return null;

            var sanitizedUsername = SanitizeFormulaChars(dto.Username?.Trim() ?? string.Empty);
            var sanitizedEmail = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim();

            if (string.IsNullOrWhiteSpace(sanitizedUsername))
                throw new ArgumentException("Username is required.", nameof(dto.Username));

            if (!string.IsNullOrWhiteSpace(sanitizedEmail) && !EmailRegex.IsMatch(sanitizedEmail))
                throw new ArgumentException("Invalid email format.", nameof(dto.Email));

            supplier.Username = sanitizedUsername;
            supplier.Email = sanitizedEmail;
            supplier.UpdatedAt = DateTime.UtcNow;

            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplier.SupplierId,
                Action = "SupplierUpdated",
                PreviousStatus = supplier.OverallStatus.ToString(),
                NewStatus = supplier.OverallStatus.ToString(),
                Remarks = $"Username/Email updated by admin. Username: {sanitizedUsername}, Email: {sanitizedEmail ?? "N/A"}",
                PerformedByRole = "Admin",
                PerformedByUserId = adminId ?? 1,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            return await GetByIdAsync(id);
        }

        public async Task<bool> SetActiveStatusAsync(int id, bool isActive, int? adminId = null)
        {
            var supplier = await _context.Suppliers.FirstOrDefaultAsync(s => s.SupplierId == id);
            if (supplier == null) return false;

            supplier.IsActive = isActive;
            supplier.UpdatedAt = DateTime.UtcNow;

            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplier.SupplierId,
                Action = isActive ? "SupplierActivated" : "SupplierDeactivated",
                PreviousStatus = supplier.OverallStatus.ToString(),
                NewStatus = supplier.OverallStatus.ToString(),
                Remarks = $"Supplier {(isActive ? "activated" : "deactivated")} by admin",
                PerformedByRole = "Admin",
                PerformedByUserId = adminId ?? 1,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return true;
        }

        public Task<byte[]> GenerateTemplateAsync()
        {
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Suppliers");

            // Header styling
            worksheet.Cell(1, 1).Value = "Supplier ID";
            worksheet.Cell(1, 2).Value = "Username";
            worksheet.Cell(1, 3).Value = "Email";

            var headerRow = worksheet.Row(1);
            headerRow.Style.Font.Bold = true;
            headerRow.Style.Font.FontColor = XLColor.White;
            headerRow.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B4F6C");
            headerRow.Height = 25;

            // Sample rows
            worksheet.Cell(2, 1).Value = "SUP-1001";
            worksheet.Cell(2, 2).Value = "Al Falah Trading LLC";
            worksheet.Cell(2, 3).Value = "contact@alfalahtrading.ae";

            worksheet.Cell(3, 1).Value = "SUP-1002";
            worksheet.Cell(3, 2).Value = "Emirates Food Distributors";
            worksheet.Cell(3, 3).Value = "accounts@emiratesfood.ae";

            worksheet.Columns().AdjustToContents();

            using var memoryStream = new MemoryStream();
            workbook.SaveAs(memoryStream);
            return Task.FromResult(memoryStream.ToArray());
        }

        public Task<byte[]> ExportCredentialsToExcelAsync(List<ExportCredentialItemDto> credentials)
        {
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Credentials");

            worksheet.Cell(1, 1).Value = "Supplier ID";
            worksheet.Cell(1, 2).Value = "Username";
            worksheet.Cell(1, 3).Value = "Email";
            worksheet.Cell(1, 4).Value = "Temporary Password";
            worksheet.Cell(1, 5).Value = "Email Status";

            var headerRow = worksheet.Row(1);
            headerRow.Style.Font.Bold = true;
            headerRow.Style.Font.FontColor = XLColor.White;
            headerRow.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B4F6C");
            headerRow.Height = 25;

            int row = 2;
            foreach (var item in credentials)
            {
                worksheet.Cell(row, 1).SetValue(EscapeFormulaForExport(item.SupplierCode));
                worksheet.Cell(row, 2).SetValue(EscapeFormulaForExport(item.Username));
                worksheet.Cell(row, 3).SetValue(EscapeFormulaForExport(item.Email ?? string.Empty));
                worksheet.Cell(row, 4).SetValue(EscapeFormulaForExport(item.TemporaryPassword));
                worksheet.Cell(row, 4).Style.Font.FontName = "Consolas";
                worksheet.Cell(row, 5).SetValue(EscapeFormulaForExport(item.EmailStatus));
                row++;
            }

            worksheet.Columns().AdjustToContents();

            using var memoryStream = new MemoryStream();
            workbook.SaveAs(memoryStream);
            return Task.FromResult(memoryStream.ToArray());
        }

        public async Task<ImportSummaryDto> ImportFromExcelAsync(Stream fileStream, int? adminId = null)
        {
            // Validate PK zip header: 0x50, 0x4B, 0x03, 0x04
            if (!fileStream.CanSeek)
            {
                var ms = new MemoryStream();
                await fileStream.CopyToAsync(ms);
                ms.Position = 0;
                fileStream = ms;
            }

            fileStream.Position = 0;
            var headerBytes = new byte[4];
            var bytesRead = await fileStream.ReadAsync(headerBytes, 0, 4);
            if (bytesRead < 4 || headerBytes[0] != 0x50 || headerBytes[1] != 0x4B || headerBytes[2] != 0x03 || headerBytes[3] != 0x04)
            {
                throw new ArgumentException("The uploaded file is not a valid Excel (.xlsx) file.");
            }
            fileStream.Position = 0;

            // Zip-bomb protection: cap total uncompressed entry size at 50 MB
            const long maxUncompressedBytes = 50L * 1024 * 1024;
            using (var archive = new System.IO.Compression.ZipArchive(fileStream, System.IO.Compression.ZipArchiveMode.Read, leaveOpen: true))
            {
                long totalUncompressed = 0;
                foreach (var entry in archive.Entries)
                {
                    totalUncompressed += entry.Length;
                    if (totalUncompressed > maxUncompressedBytes)
                    {
                        throw new ArgumentException("The uploaded Excel file exceeds the maximum allowed uncompressed size.");
                    }
                }
            }
            fileStream.Position = 0;

            using var workbook = new XLWorkbook(fileStream);
            var worksheet = workbook.Worksheets.FirstOrDefault();
            if (worksheet == null || worksheet.RowsUsed().Count() <= 1)
            {
                throw new ArgumentException("The Excel workbook is empty or has no data rows.");
            }

            // Read header row
            var headerRow = worksheet.Row(1);
            int codeCol = -1, userCol = -1, emailCol = -1;

            for (int col = 1; col <= headerRow.LastCellUsed().Address.ColumnNumber; col++)
            {
                var text = headerRow.Cell(col).GetString().Trim().ToLower();
                if (text is "supplier id" or "supplier code" or "suppliercode" or "supplierid")
                    codeCol = col;
                else if (text is "username" or "supplier name" or "company name" or "name")
                    userCol = col;
                else if (text is "email" or "email address" or "emailaddress")
                    emailCol = col;
            }

            if (codeCol == -1 || userCol == -1)
            {
                var missing = new List<string>();
                if (codeCol == -1) missing.Add("'Supplier ID'");
                if (userCol == -1) missing.Add("'Username'");
                throw new ArgumentException($"Missing required column header(s): {string.Join(", ", missing)}.");
            }

            var usedRows = worksheet.RowsUsed().Skip(1).ToList();
            if (usedRows.Count > 2000)
            {
                throw new ArgumentException("Excel import exceeds the maximum limit of 2,000 rows.");
            }

            var summary = new ImportSummaryDto
            {
                TotalRows = usedRows.Count
            };

            // Pre-fetch all existing SupplierCodes from DB in lowercase for fast collision checking
            var existingDbCodes = await _context.Suppliers
                .Select(s => s.SupplierCode.ToLower())
                .ToHashSetAsync();

            var seenFileCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            int expiryDays = _configuration.GetValue<int?>("SupplierPortal:TempPasswordExpiryDays") ?? 7;

            // We will batch process in chunks of 50
            const int batchSize = 50;
            var currentBatchSuppliers = new List<(Supplier supplier, string plainPassword, CreatedCredentialsDto credDto)>();

            for (int i = 0; i < usedRows.Count; i++)
            {
                var row = usedRows[i];
                int rowNumber = row.RowNumber();

                var rawCode = GetCellText(row.Cell(codeCol));
                var rawUser = GetCellText(row.Cell(userCol));
                var rawEmail = emailCol != -1 ? GetCellText(row.Cell(emailCol)) : null;

                if (string.IsNullOrWhiteSpace(rawCode) && string.IsNullOrWhiteSpace(rawUser) && string.IsNullOrWhiteSpace(rawEmail))
                {
                    summary.TotalRows--;
                    continue;
                }

                var code = SanitizeFormulaChars(rawCode);
                var username = SanitizeFormulaChars(rawUser);
                var email = string.IsNullOrWhiteSpace(rawEmail) ? null : rawEmail;

                // Validation checks
                if (string.IsNullOrWhiteSpace(code))
                {
                    summary.Failed.Add(new ImportFailedRowDto
                    {
                        RowNumber = rowNumber,
                        SupplierCode = string.Empty,
                        Reason = "Missing Supplier ID"
                    });
                    continue;
                }

                if (string.IsNullOrWhiteSpace(username))
                {
                    summary.Failed.Add(new ImportFailedRowDto
                    {
                        RowNumber = rowNumber,
                        SupplierCode = code,
                        Reason = "Missing Username"
                    });
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(email) && (!EmailRegex.IsMatch(email) || email.Length > 200))
                {
                    summary.Failed.Add(new ImportFailedRowDto
                    {
                        RowNumber = rowNumber,
                        SupplierCode = code,
                        Reason = "Invalid email"
                    });
                    continue;
                }

                var codeLower = code.ToLower();

                if (seenFileCodes.Contains(codeLower))
                {
                    summary.Failed.Add(new ImportFailedRowDto
                    {
                        RowNumber = rowNumber,
                        SupplierCode = code,
                        Reason = "Duplicate in file"
                    });
                    continue;
                }

                if (existingDbCodes.Contains(codeLower))
                {
                    summary.Failed.Add(new ImportFailedRowDto
                    {
                        RowNumber = rowNumber,
                        SupplierCode = code,
                        Reason = "Supplier ID already exists"
                    });
                    continue;
                }

                // Valid row! Add to seen and build entity
                seenFileCodes.Add(codeLower);
                existingDbCodes.Add(codeLower);

                var tempPassword = PasswordGenerator.GenerateTemporaryPassword(8);
                var passwordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword, 11);

                var supplier = new Supplier
                {
                    SupplierCode = code,
                    Username = username,
                    Email = email,
                    PasswordHash = passwordHash,
                    IsDefaultPassword = true,
                    IsActive = true,
                    OverallStatus = OverallStatus.Draft,
                    CredentialsEmailStatus = string.IsNullOrWhiteSpace(email) ? CredentialsEmailStatus.NotProvided : CredentialsEmailStatus.NotProvided,
                    TempPasswordExpiresAt = DateTime.UtcNow.AddDays(expiryDays),
                    CreatedByAdminId = adminId,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                foreach (var sc in SectionCodes)
                {
                    supplier.SectionStatuses.Add(new SupplierSectionStatus
                    {
                        SectionCode = sc,
                        Status = SectionStatus.NotStarted
                    });
                }

                supplier.SubmissionHistory.Add(new SupplierSubmissionHistory
                {
                    Action = "AccountCreated",
                    PreviousStatus = string.Empty,
                    NewStatus = OverallStatus.Draft.ToString(),
                    Remarks = $"Supplier account imported from Excel row {rowNumber}",
                    PerformedByRole = "Admin",
                    PerformedByUserId = adminId ?? 1,
                    CreatedAt = DateTime.UtcNow
                });

                var credDto = new CreatedCredentialsDto
                {
                    SupplierCode = code,
                    Username = username,
                    Email = email,
                    TemporaryPassword = tempPassword,
                    EmailStatus = supplier.CredentialsEmailStatus.ToString()
                };

                currentBatchSuppliers.Add((supplier, tempPassword, credDto));

                // If batch full or end of rows, commit
                if (currentBatchSuppliers.Count >= batchSize || i == usedRows.Count - 1)
                {
                    await ProcessBatchAsync(currentBatchSuppliers, summary);
                    currentBatchSuppliers.Clear();
                }
            }

            // If any remaining in batch
            if (currentBatchSuppliers.Count > 0)
            {
                await ProcessBatchAsync(currentBatchSuppliers, summary);
                currentBatchSuppliers.Clear();
            }

            summary.CreatedCount = summary.Created.Count;
            summary.FailedCount = summary.Failed.Count;

            return summary;
        }

        private async Task ProcessBatchAsync(
            List<(Supplier supplier, string plainPassword, CreatedCredentialsDto credDto)> batch,
            ImportSummaryDto summary)
        {
            if (batch.Count == 0) return;

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                foreach (var item in batch)
                {
                    // Dispatch email if provided (Failure does NOT stop creation)
                    if (!string.IsNullOrWhiteSpace(item.supplier.Email))
                    {
                        var emailSent = await _emailService.SendCredentialsEmailAsync(item.supplier.Email, item.supplier.SupplierCode, item.plainPassword);
                        item.supplier.CredentialsEmailStatus = emailSent ? CredentialsEmailStatus.Sent : CredentialsEmailStatus.Failed;
                        item.credDto.EmailStatus = item.supplier.CredentialsEmailStatus.ToString();
                    }

                    _context.Suppliers.Add(item.supplier);
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                foreach (var item in batch)
                {
                    summary.Created.Add(item.credDto);
                }
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Failed to persist batch of {Count} suppliers during Excel import.", batch.Count);
                // Mark batch rows as failed
                foreach (var item in batch)
                {
                    summary.Failed.Add(new ImportFailedRowDto
                    {
                        RowNumber = 0,
                        SupplierCode = item.supplier.SupplierCode,
                        Reason = "Database error while saving batch: " + ex.Message
                    });
                }
            }
        }

        private static string GetCellText(IXLCell cell)
        {
            if (cell.IsEmpty()) return string.Empty;
            if (cell.HasFormula) return "=" + cell.FormulaA1;
            return cell.Value.ToString()?.Trim() ?? string.Empty;
        }

        private static string SanitizeFormulaChars(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            // Strip leading =, +, -, @ to prevent formula injection
            return input.TrimStart('=', '+', '-', '@').Trim();
        }

        public static string EscapeFormulaForExport(string? input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            char first = input[0];
            if (first is '=' or '+' or '-' or '@' or '\t' or '\r')
            {
                return "'" + input;
            }
            return input;
        }
    }
}
