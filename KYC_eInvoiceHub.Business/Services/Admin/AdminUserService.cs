using System.Security.Cryptography;
using KYC_eInvoiceHub.Business.DTOs.AdminUsers;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KYC_eInvoiceHub.Business.Services.Admin
{
    public class AdminUserService : IAdminUserService
    {
        private const int BcryptWorkFactor = 11;

        // Unambiguous character sets (excludes 0, O, o, 1, l, I)
        private const string UpperChars = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        private const string LowerChars = "abcdefghijkmnpqrstuvwxyz";
        private const string DigitChars = "23456789";
        private const string SymbolChars = "!@#$%^&*-_=+";
        private const string AllChars = UpperChars + LowerChars + DigitChars + SymbolChars;

        private readonly AppDbContext _dbContext;
        private readonly ILogger<AdminUserService> _logger;

        public AdminUserService(AppDbContext dbContext, ILogger<AdminUserService> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task<AdminUserDto> CreateAsync(
            CreateAdminUserRequestDto request,
            int performedByAdminId,
            CancellationToken cancellationToken = default)
        {
            var normalizedUserName = request.UserName.Trim();
            var lowerUserName = normalizedUserName.ToLowerInvariant();

            var exists = await _dbContext.AdminUsers
                .AsNoTracking()
                .AnyAsync(a => a.Username.ToLower() == lowerUserName, cancellationToken);

            if (exists)
            {
                throw new AdminUserOperationException(
                    409,
                    "USERNAME_EXISTS",
                    "An admin account with this user name already exists.");
            }

            var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password, BcryptWorkFactor);
            var now = DateTime.UtcNow;
            var role = ParseRoleOrDefault(request.Role, AdminRole.User);

            var admin = new AdminUser
            {
                Username = normalizedUserName,
                Email = null,
                PasswordHash = passwordHash,
                FullName = request.FullName?.Trim() ?? string.Empty,
                Role = role,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            _dbContext.AdminUsers.Add(admin);
            await _dbContext.SaveChangesAsync(cancellationToken);

            _dbContext.AdminUserAuditLogs.Add(new AdminUserAuditLog
            {
                TargetAdminUserId = admin.AdminUserId,
                PerformedByAdminUserId = performedByAdminId,
                Action = "Created",
                Details = null,
                CreatedAt = now
            });
            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Admin user created. TargetAdminUserId={TargetAdminUserId}, PerformedByAdminUserId={PerformedByAdminUserId}",
                admin.AdminUserId, performedByAdminId);

            return MapToDto(admin);
        }

        public async Task<PagedAdminUsersDto> GetPagedAsync(
            AdminUserQueryDto query,
            CancellationToken cancellationToken = default)
        {
            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 1, 100);

            var q = _dbContext.AdminUsers.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim().ToLowerInvariant();
                q = q.Where(a =>
                    a.Username.ToLower().Contains(term) ||
                    a.FullName.ToLower().Contains(term));
            }

            if (query.IsActive.HasValue)
            {
                q = q.Where(a => a.IsActive == query.IsActive.Value);
            }

            var totalCount = await q.CountAsync(cancellationToken);

            var items = await q
                .OrderByDescending(a => a.CreatedAt)
                .ThenBy(a => a.AdminUserId)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(a => new AdminUserDto
                {
                    Id = a.AdminUserId,
                    UserName = a.Username,
                    FullName = a.FullName,
                    Role = a.Role.ToString(),
                    IsActive = a.IsActive,
                    CreatedAt = a.CreatedAt,
                    LastLoginAt = a.LastLoginAt
                })
                .ToListAsync(cancellationToken);

            return new PagedAdminUsersDto
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<AdminUserDto?> GetByIdAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return await _dbContext.AdminUsers
                .AsNoTracking()
                .Where(a => a.AdminUserId == id)
                .Select(a => new AdminUserDto
                {
                    Id = a.AdminUserId,
                    UserName = a.Username,
                    FullName = a.FullName,
                    Role = a.Role.ToString(),
                    IsActive = a.IsActive,
                    CreatedAt = a.CreatedAt,
                    LastLoginAt = a.LastLoginAt
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<AdminUserDto> UpdateAsync(
            int id,
            UpdateAdminUserRequestDto request,
            int performedByAdminId,
            CancellationToken cancellationToken = default)
        {
            var admin = await _dbContext.AdminUsers
                .FirstOrDefaultAsync(a => a.AdminUserId == id, cancellationToken)
                ?? throw new AdminUserOperationException(404, "NOT_FOUND", "Admin user not found.");

            var statusChanged = admin.IsActive != request.IsActive;
            if (statusChanged && !request.IsActive)
            {
                await EnsureCanDeactivateAsync(admin, performedByAdminId, cancellationToken);
            }

            var previousRole = admin.Role;
            var newRole = string.IsNullOrWhiteSpace(request.Role)
                ? admin.Role
                : ParseRoleOrDefault(request.Role, admin.Role);
            var roleChanged = newRole != previousRole;

            if (roleChanged)
            {
                if (admin.AdminUserId == performedByAdminId)
                {
                    throw new AdminUserOperationException(
                        400,
                        "CANNOT_CHANGE_OWN_ROLE",
                        "You cannot change your own role.");
                }

                if (admin.IsActive && previousRole == AdminRole.Admin && newRole != AdminRole.Admin)
                {
                    var activeAdminCount = await _dbContext.AdminUsers
                        .AsNoTracking()
                        .CountAsync(a => a.IsActive && a.Role == AdminRole.Admin, cancellationToken);

                    if (activeAdminCount <= 1)
                    {
                        throw new AdminUserOperationException(
                            400,
                            "LAST_ADMIN",
                            "Cannot demote the last active Admin account.");
                    }
                }
            }

            var now = DateTime.UtcNow;
            admin.FullName = request.FullName?.Trim() ?? string.Empty;
            admin.IsActive = request.IsActive;
            admin.Role = newRole;
            admin.UpdatedAt = now;

            if (roleChanged)
            {
                _dbContext.AdminUserAuditLogs.Add(new AdminUserAuditLog
                {
                    TargetAdminUserId = admin.AdminUserId,
                    PerformedByAdminUserId = performedByAdminId,
                    Action = "RoleChanged",
                    Details = $"Role changed from {previousRole} to {newRole}",
                    CreatedAt = now
                });
            }

            var action = statusChanged
                ? (request.IsActive ? "Activated" : "Deactivated")
                : "Updated";

            if (!roleChanged || statusChanged)
            {
                _dbContext.AdminUserAuditLogs.Add(new AdminUserAuditLog
                {
                    TargetAdminUserId = admin.AdminUserId,
                    PerformedByAdminUserId = performedByAdminId,
                    Action = action,
                    Details = null,
                    CreatedAt = now
                });
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Admin user updated. Action={Action}, RoleChanged={RoleChanged}, TargetAdminUserId={TargetAdminUserId}, PerformedByAdminUserId={PerformedByAdminUserId}",
                action, roleChanged, admin.AdminUserId, performedByAdminId);

            return MapToDto(admin);
        }

        public async Task ResetPasswordAsync(
            int id,
            ResetAdminPasswordRequestDto request,
            int performedByAdminId,
            CancellationToken cancellationToken = default)
        {
            if (id == performedByAdminId)
            {
                throw new AdminUserOperationException(
                    400,
                    "USE_CHANGE_PASSWORD",
                    "To change your own password, use the Change Password flow.");
            }

            var admin = await _dbContext.AdminUsers
                .FirstOrDefaultAsync(a => a.AdminUserId == id, cancellationToken)
                ?? throw new AdminUserOperationException(404, "NOT_FOUND", "Admin user not found.");

            if (string.Equals(request.NewPassword, admin.Username, StringComparison.OrdinalIgnoreCase))
            {
                throw new AdminUserOperationException(
                    400,
                    "PASSWORD_EQUALS_USERNAME",
                    "Password must not be the same as the user name.");
            }

            admin.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword, BcryptWorkFactor);
            admin.UpdatedAt = DateTime.UtcNow;

            _dbContext.AdminUserAuditLogs.Add(new AdminUserAuditLog
            {
                TargetAdminUserId = admin.AdminUserId,
                PerformedByAdminUserId = performedByAdminId,
                Action = "PasswordReset",
                Details = null,
                CreatedAt = DateTime.UtcNow
            });

            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Admin password reset. TargetAdminUserId={TargetAdminUserId}, PerformedByAdminUserId={PerformedByAdminUserId}",
                admin.AdminUserId, performedByAdminId);
        }

        public async Task<AdminUserDto> SetStatusAsync(
            int id,
            bool isActive,
            int performedByAdminId,
            CancellationToken cancellationToken = default)
        {
            var admin = await _dbContext.AdminUsers
                .FirstOrDefaultAsync(a => a.AdminUserId == id, cancellationToken)
                ?? throw new AdminUserOperationException(404, "NOT_FOUND", "Admin user not found.");

            if (!isActive)
            {
                await EnsureCanDeactivateAsync(admin, performedByAdminId, cancellationToken);
            }

            if (admin.IsActive != isActive)
            {
                admin.IsActive = isActive;
                admin.UpdatedAt = DateTime.UtcNow;

                var action = isActive ? "Activated" : "Deactivated";
                _dbContext.AdminUserAuditLogs.Add(new AdminUserAuditLog
                {
                    TargetAdminUserId = admin.AdminUserId,
                    PerformedByAdminUserId = performedByAdminId,
                    Action = action,
                    Details = null,
                    CreatedAt = DateTime.UtcNow
                });

                await _dbContext.SaveChangesAsync(cancellationToken);

                _logger.LogInformation(
                    "Admin user status changed. Action={Action}, TargetAdminUserId={TargetAdminUserId}, PerformedByAdminUserId={PerformedByAdminUserId}",
                    action, admin.AdminUserId, performedByAdminId);
            }

            return MapToDto(admin);
        }

        public string GenerateStrongPassword()
        {
            const int length = 12;
            var chars = new char[length];
            chars[0] = UpperChars[RandomNumberGenerator.GetInt32(UpperChars.Length)];
            chars[1] = LowerChars[RandomNumberGenerator.GetInt32(LowerChars.Length)];
            chars[2] = DigitChars[RandomNumberGenerator.GetInt32(DigitChars.Length)];
            chars[3] = SymbolChars[RandomNumberGenerator.GetInt32(SymbolChars.Length)];

            for (int i = 4; i < length; i++)
            {
                chars[i] = AllChars[RandomNumberGenerator.GetInt32(AllChars.Length)];
            }

            // Fisher-Yates shuffle using cryptographically secure RNG
            for (int i = length - 1; i > 0; i--)
            {
                int j = RandomNumberGenerator.GetInt32(i + 1);
                (chars[i], chars[j]) = (chars[j], chars[i]);
            }

            return new string(chars);
        }

        private async Task EnsureCanDeactivateAsync(
            AdminUser target,
            int performedByAdminId,
            CancellationToken cancellationToken)
        {
            if (target.AdminUserId == performedByAdminId)
            {
                throw new AdminUserOperationException(
                    400,
                    "CANNOT_DEACTIVATE_SELF",
                    "You cannot deactivate your own admin account.");
            }

            if (target.IsActive && target.Role == AdminRole.Admin)
            {
                var activeAdminCount = await _dbContext.AdminUsers
                    .AsNoTracking()
                    .CountAsync(a => a.IsActive && a.Role == AdminRole.Admin, cancellationToken);

                if (activeAdminCount <= 1)
                {
                    throw new AdminUserOperationException(
                        400,
                        "LAST_ADMIN",
                        "Cannot deactivate the last active admin account.");
                }
            }
        }

        private static AdminRole ParseRoleOrDefault(string? rawRole, AdminRole defaultRole)
        {
            if (string.IsNullOrWhiteSpace(rawRole))
                return defaultRole;

            if (Enum.TryParse<AdminRole>(rawRole.Trim(), ignoreCase: true, out var parsed))
                return parsed;

            throw new AdminUserOperationException(400, "INVALID_ROLE", "Role must be either Admin or User.");
        }

        private static AdminUserDto MapToDto(AdminUser admin) => new()
        {
            Id = admin.AdminUserId,
            UserName = admin.Username,
            FullName = admin.FullName,
            Role = admin.Role.ToString(),
            IsActive = admin.IsActive,
            CreatedAt = admin.CreatedAt,
            LastLoginAt = admin.LastLoginAt
        };
    }
}
