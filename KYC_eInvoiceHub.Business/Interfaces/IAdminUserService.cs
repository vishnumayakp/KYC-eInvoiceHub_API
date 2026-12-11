using KYC_eInvoiceHub.Business.DTOs.AdminUsers;

namespace KYC_eInvoiceHub.Business.Interfaces
{
    public class AdminUserOperationException : Exception
    {
        public int StatusCode { get; }
        public string ErrorCode { get; }

        public AdminUserOperationException(int statusCode, string errorCode, string message)
            : base(message)
        {
            StatusCode = statusCode;
            ErrorCode = errorCode;
        }
    }

    public interface IAdminUserService
    {
        Task<AdminUserDto> CreateAsync(
            CreateAdminUserRequestDto request,
            int performedByAdminId,
            CancellationToken cancellationToken = default);

        Task<PagedAdminUsersDto> GetPagedAsync(
            AdminUserQueryDto query,
            CancellationToken cancellationToken = default);

        Task<AdminUserDto?> GetByIdAsync(
            int id,
            CancellationToken cancellationToken = default);

        Task<AdminUserDto> UpdateAsync(
            int id,
            UpdateAdminUserRequestDto request,
            int performedByAdminId,
            CancellationToken cancellationToken = default);

        Task ResetPasswordAsync(
            int id,
            ResetAdminPasswordRequestDto request,
            int performedByAdminId,
            CancellationToken cancellationToken = default);

        Task<AdminUserDto> SetStatusAsync(
            int id,
            bool isActive,
            int performedByAdminId,
            CancellationToken cancellationToken = default);

        string GenerateStrongPassword();
    }
}
