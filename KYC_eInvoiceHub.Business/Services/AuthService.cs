using KYC_eInvoiceHub.Business.DTOs.Auth;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace KYC_eInvoiceHub.Business.Services
{
    public class AuthService : IAuthService
    {
        private static readonly string DummyBcryptHash =
            BCrypt.Net.BCrypt.HashPassword("DummyTimingEqualization#2026", workFactor: 11);

        private readonly AppDbContext _dbContext;
        private readonly IJwtTokenService _jwtTokenService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AuthService> _logger;
        private readonly PasswordHasher<AdminUser> _passwordHasher;

        public AuthService(
            AppDbContext dbContext,
            IJwtTokenService jwtTokenService,
            IConfiguration configuration,
            ILogger<AuthService> logger)
        {
            _dbContext = dbContext;
            _jwtTokenService = jwtTokenService;
            _configuration = configuration;
            _logger = logger;
            _passwordHasher = new PasswordHasher<AdminUser>();
        }

        private bool VerifyAdminPassword(AdminUser admin, string plainPassword)
        {
            if (string.IsNullOrEmpty(admin.PasswordHash)) return false;

            if (admin.PasswordHash.StartsWith("$2a$", StringComparison.Ordinal) ||
                admin.PasswordHash.StartsWith("$2b$", StringComparison.Ordinal) ||
                admin.PasswordHash.StartsWith("$2y$", StringComparison.Ordinal))
            {
                try
                {
                    return BCrypt.Net.BCrypt.Verify(plainPassword, admin.PasswordHash);
                }
                catch
                {
                    return false;
                }
            }

            return _passwordHasher.VerifyHashedPassword(admin, admin.PasswordHash, plainPassword)
                != PasswordVerificationResult.Failed;
        }

        public async Task<AuthResponseDto?> AdminLoginAsync(
            AdminLoginRequestDto request,
            CancellationToken cancellationToken = default)
        {
            var identifier = request.UsernameOrEmail.Trim();

            var admin = await _dbContext.AdminUsers
                .FirstOrDefaultAsync(
                    a => a.Username == identifier || (a.Email != null && a.Email == identifier),
                    cancellationToken);

            if (admin == null || !admin.IsActive)
            {
                // Equalize response timing to mitigate user enumeration
                BCrypt.Net.BCrypt.Verify(request.Password, DummyBcryptHash);
                return null;
            }

            if (!VerifyAdminPassword(admin, request.Password))
            {
                return null;
            }

            admin.LastLoginAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);

            var (token, expiresAt) = _jwtTokenService.GenerateAdminToken(admin);

            return new AuthResponseDto
            {
                Token = token,
                Role = admin.Role.ToString(),
                Username = admin.Username,
                FullName = admin.FullName,
                ExpiresAt = expiresAt
            };
        }

        public async Task<SupplierLoginResult> SupplierLoginAsync(
            SupplierLoginRequestDto request,
            CancellationToken cancellationToken = default)
        {
            var code = request.SupplierCode?.Trim() ?? string.Empty;
            const string genericError = "Invalid Supplier ID or password";

            if (string.IsNullOrWhiteSpace(code))
            {
                return new SupplierLoginResult
                {
                    IsSuccess = false,
                    StatusCode = 401,
                    ErrorMessage = genericError
                };
            }

            var supplier = await _dbContext.Suppliers
                .FirstOrDefaultAsync(s => s.SupplierCode.ToLower() == code.ToLower(), cancellationToken);

            if (supplier == null)
            {
                // Equalize response timing to mitigate Supplier ID enumeration; no valid FK -> do NOT write history
                BCrypt.Net.BCrypt.Verify(request.Password, DummyBcryptHash);
                return new SupplierLoginResult
                {
                    IsSuccess = false,
                    StatusCode = 401,
                    ErrorMessage = genericError
                };
            }

            var now = DateTime.UtcNow;

            // Check lockout
            if (supplier.LockoutEnd.HasValue && supplier.LockoutEnd.Value > now)
            {
                var remainingMinutes = (int)Math.Ceiling((supplier.LockoutEnd.Value - now).TotalMinutes);
                if (remainingMinutes < 1) remainingMinutes = 1;

                return new SupplierLoginResult
                {
                    IsSuccess = false,
                    StatusCode = 429,
                    ErrorCode = "ACCOUNT_LOCKED",
                    ErrorMessage = $"Account is temporarily locked due to multiple failed login attempts. Please try again in {remainingMinutes} minute(s).",
                    LockoutRemainingMinutes = remainingMinutes
                };
            }

            // Check active
            if (!supplier.IsActive)
            {
                return new SupplierLoginResult
                {
                    IsSuccess = false,
                    StatusCode = 401,
                    ErrorMessage = genericError
                };
            }

            // Verify password
            bool isValid = false;
            try
            {
                isValid = BCrypt.Net.BCrypt.Verify(request.Password, supplier.PasswordHash);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "BCrypt verification failed for supplier {SupplierCode}", supplier.SupplierCode);
                isValid = false;
            }

            if (!isValid)
            {
                supplier.FailedLoginCount += 1;
                var maxAttempts = _configuration.GetValue<int?>("SupplierPortal:MaxFailedAttempts") ?? 5;
                var lockoutMinutes = _configuration.GetValue<int?>("SupplierPortal:LockoutMinutes") ?? 15;

                if (supplier.FailedLoginCount >= maxAttempts)
                {
                    supplier.LockoutEnd = now.AddMinutes(lockoutMinutes);
                    supplier.FailedLoginCount = 0;

                    supplier.SubmissionHistory.Add(new SupplierSubmissionHistory
                    {
                        Action = "LoginLockedOut",
                        PreviousStatus = supplier.OverallStatus.ToString(),
                        NewStatus = supplier.OverallStatus.ToString(),
                        Remarks = $"Account locked for {lockoutMinutes} minutes after reaching maximum failed attempts ({maxAttempts}).",
                        PerformedByRole = "Supplier",
                        PerformedByUserId = supplier.SupplierId,
                        CreatedAt = now
                    });

                    await _dbContext.SaveChangesAsync(cancellationToken);

                    return new SupplierLoginResult
                    {
                        IsSuccess = false,
                        StatusCode = 429,
                        ErrorCode = "ACCOUNT_LOCKED",
                        ErrorMessage = $"Account is temporarily locked due to multiple failed login attempts. Please try again in {lockoutMinutes} minute(s).",
                        LockoutRemainingMinutes = lockoutMinutes
                    };
                }

                await _dbContext.SaveChangesAsync(cancellationToken);

                return new SupplierLoginResult
                {
                    IsSuccess = false,
                    StatusCode = 401,
                    ErrorMessage = genericError
                };
            }

            // Check expired temporary password
            if (supplier.IsDefaultPassword && supplier.TempPasswordExpiresAt.HasValue && supplier.TempPasswordExpiresAt.Value < now)
            {
                return new SupplierLoginResult
                {
                    IsSuccess = false,
                    StatusCode = 403,
                    ErrorCode = "TEMP_PASSWORD_EXPIRED",
                    ErrorMessage = "Your temporary password has expired. Please contact Safari Hypermarket to receive a new one."
                };
            }

            // Success
            supplier.FailedLoginCount = 0;
            supplier.LockoutEnd = null;
            supplier.LastLoginAt = now;

            supplier.SubmissionHistory.Add(new SupplierSubmissionHistory
            {
                Action = "SupplierLogin",
                PreviousStatus = supplier.OverallStatus.ToString(),
                NewStatus = supplier.OverallStatus.ToString(),
                Remarks = "Supplier logged in successfully.",
                PerformedByRole = "Supplier",
                PerformedByUserId = supplier.SupplierId,
                CreatedAt = now
            });

            await _dbContext.SaveChangesAsync(cancellationToken);

            var (token, expiresAt) = _jwtTokenService.GenerateSupplierToken(supplier);

            return new SupplierLoginResult
            {
                IsSuccess = true,
                StatusCode = 200,
                Response = new SupplierLoginResponseDto
                {
                    Token = token,
                    ExpiresAt = expiresAt,
                    IsDefaultPassword = supplier.IsDefaultPassword,
                    Supplier = new SupplierInfoDto
                    {
                        SupplierCode = supplier.SupplierCode,
                        Username = supplier.Username,
                        OverallStatus = supplier.OverallStatus.ToString()
                    }
                }
            };
        }

        public async Task<SupplierLoginResponseDto> ChangeDefaultPasswordAsync(
            int supplierId,
            ChangeDefaultPasswordRequestDto request,
            CancellationToken cancellationToken = default)
        {
            var supplier = await _dbContext.Suppliers
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken);

            if (supplier == null)
            {
                throw new KeyNotFoundException("Supplier not found.");
            }

            if (!supplier.IsDefaultPassword)
            {
                throw new InvalidOperationException("Default password has already been changed.");
            }

            bool currentValid = false;
            try
            {
                currentValid = BCrypt.Net.BCrypt.Verify(request.CurrentPassword, supplier.PasswordHash);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "BCrypt verify current password failed for supplier {SupplierId}", supplierId);
            }

            if (!currentValid)
            {
                throw new ArgumentException("Current password is incorrect.");
            }

            // Prevent new password from equaling current password, Supplier ID or username
            if (string.Equals(request.NewPassword, request.CurrentPassword, StringComparison.Ordinal))
            {
                throw new ArgumentException("New password cannot be the same as the current password.");
            }

            if (string.Equals(request.NewPassword, supplier.SupplierCode, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(request.NewPassword, supplier.Username, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("New password cannot equal your Supplier ID or Username.");
            }

            var now = DateTime.UtcNow;
            supplier.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword, 11);
            supplier.IsDefaultPassword = false;
            supplier.PasswordChangedAt = now;
            supplier.TempPasswordExpiresAt = null;
            supplier.FailedLoginCount = 0;
            supplier.LockoutEnd = null;

            supplier.SubmissionHistory.Add(new SupplierSubmissionHistory
            {
                Action = "PasswordChanged",
                PreviousStatus = supplier.OverallStatus.ToString(),
                NewStatus = supplier.OverallStatus.ToString(),
                Remarks = "Supplier changed default password on first login.",
                PerformedByRole = "Supplier",
                PerformedByUserId = supplier.SupplierId,
                CreatedAt = now
            });

            await _dbContext.SaveChangesAsync(cancellationToken);

            var (token, expiresAt) = _jwtTokenService.GenerateSupplierToken(supplier);

            return new SupplierLoginResponseDto
            {
                Token = token,
                ExpiresAt = expiresAt,
                IsDefaultPassword = false,
                Supplier = new SupplierInfoDto
                {
                    SupplierCode = supplier.SupplierCode,
                    Username = supplier.Username,
                    OverallStatus = supplier.OverallStatus.ToString()
                }
            };
        }

        public async Task ChangePasswordAsync(
            int userId,
            string role,
            ChangePasswordRequestDto request,
            CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;

            if (role == "Admin" || role == "User")
            {
                var admin = await _dbContext.AdminUsers
                    .FirstOrDefaultAsync(a => a.AdminUserId == userId, cancellationToken);
                if (admin == null) throw new KeyNotFoundException("Admin user not found.");

                if (!VerifyAdminPassword(admin, request.CurrentPassword))
                {
                    throw new ArgumentException("Current password is incorrect.");
                }

                if (string.Equals(request.NewPassword, admin.Username, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException("New password cannot equal your Username.");
                }

                admin.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword, 11);
                admin.UpdatedAt = now;
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            else if (role == "Supplier")
            {
                var supplier = await _dbContext.Suppliers
                    .FirstOrDefaultAsync(s => s.SupplierId == userId, cancellationToken);
                if (supplier == null) throw new KeyNotFoundException("Supplier not found.");

                if (supplier.IsDefaultPassword)
                {
                    throw new InvalidOperationException("Please complete the first-time password change first.");
                }

                bool valid = false;
                try
                {
                    valid = BCrypt.Net.BCrypt.Verify(request.CurrentPassword, supplier.PasswordHash);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "BCrypt verify current password failed for supplier {SupplierId}", userId);
                }

                if (!valid)
                {
                    throw new ArgumentException("Current password is incorrect.");
                }

                if (string.Equals(request.NewPassword, supplier.SupplierCode, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(request.NewPassword, supplier.Username, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException("New password cannot equal your Supplier ID or Username.");
                }

                supplier.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword, 11);
                supplier.PasswordChangedAt = now;
                supplier.UpdatedAt = now;

                supplier.SubmissionHistory.Add(new SupplierSubmissionHistory
                {
                    Action = "PasswordChanged",
                    PreviousStatus = supplier.OverallStatus.ToString(),
                    NewStatus = supplier.OverallStatus.ToString(),
                    Remarks = "Supplier voluntarily updated password.",
                    PerformedByRole = "Supplier",
                    PerformedByUserId = supplier.SupplierId,
                    CreatedAt = now
                });

                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            else
            {
                throw new UnauthorizedAccessException("Invalid role.");
            }
        }

        public async Task<SupplierMeResponseDto> GetSupplierMeAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            var supplier = await _dbContext.Suppliers
                .Include(s => s.SectionStatuses)
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken);

            if (supplier == null)
            {
                throw new KeyNotFoundException("Supplier not found.");
            }

            // Reuse the shared completion logic (FormProgressService) – no duplicated rules.
            var completion = FormProgressService.CalculateCompletion(supplier.SectionStatuses, supplier.OverallStatus);

            string? adminRemarks = null;
            if (supplier.OverallStatus == OverallStatus.AdditionalInformationRequired)
            {
                var details = await _dbContext.SupplierInternalVerifications
                    .AsNoTracking()
                    .Where(iv => iv.SupplierId == supplierId)
                    .Select(iv => iv.AdditionalInformationDetails)
                    .FirstOrDefaultAsync(cancellationToken);
                adminRemarks = string.IsNullOrWhiteSpace(details) ? null : details.Trim();
            }

            var submissionReference = await _dbContext.SupplierSubmissionHistory
                .AsNoTracking()
                .Where(h => h.SupplierId == supplierId &&
                            (h.Action == "FormSubmitted" || h.Action == "FormResubmitted"))
                .OrderByDescending(h => h.CreatedAt)
                .ThenByDescending(h => h.Id)
                .Select(h => h.Remarks)
                .FirstOrDefaultAsync(cancellationToken);

            return new SupplierMeResponseDto
            {
                SupplierCode = supplier.SupplierCode,
                Username = supplier.Username,
                Email = supplier.Email,
                OverallStatus = supplier.OverallStatus.ToString(),
                LastLoginAt = supplier.LastLoginAt,
                CompletionPercent = completion.CompletionPercent,
                CompletedCount = completion.CompletedCount,
                TotalSections = completion.TotalSections,
                SubmissionReference = submissionReference,
                SubmittedAt = supplier.SubmittedAt,
                AdminRemarks = adminRemarks,
                SectionStatuses = FormProgressService.BuildSections(supplier.SectionStatuses)
                    .Select(s => new SectionStatusItemDto
                    {
                        SectionCode = s.SectionCode,
                        Status = s.Status
                    }).ToList()
            };
        }

        public async Task LogoutAsync(int userId, string role, CancellationToken cancellationToken = default)
        {
            if (role == "Supplier")
            {
                var supplier = await _dbContext.Suppliers.FirstOrDefaultAsync(s => s.SupplierId == userId, cancellationToken);
                if (supplier != null)
                {
                    supplier.SubmissionHistory.Add(new SupplierSubmissionHistory
                    {
                        Action = "SupplierLogout",
                        PreviousStatus = supplier.OverallStatus.ToString(),
                        NewStatus = supplier.OverallStatus.ToString(),
                        Remarks = "Supplier signed out.",
                        PerformedByRole = "Supplier",
                        PerformedByUserId = supplier.SupplierId,
                        CreatedAt = DateTime.UtcNow
                    });
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }
            }
        }
    }
}

