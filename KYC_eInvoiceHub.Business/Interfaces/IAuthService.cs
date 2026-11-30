using KYC_eInvoiceHub.Business.DTOs.Auth;

namespace KYC_eInvoiceHub.Business.Interfaces
{
    public interface IAuthService
    {
        Task<AuthResponseDto?> AdminLoginAsync(AdminLoginRequestDto request, CancellationToken cancellationToken = default);
        Task<SupplierLoginResult> SupplierLoginAsync(SupplierLoginRequestDto request, CancellationToken cancellationToken = default);
        Task<SupplierLoginResponseDto> ChangeDefaultPasswordAsync(int supplierId, ChangeDefaultPasswordRequestDto request, CancellationToken cancellationToken = default);
        Task ChangePasswordAsync(int userId, string role, ChangePasswordRequestDto request, CancellationToken cancellationToken = default);
        Task<SupplierMeResponseDto> GetSupplierMeAsync(int supplierId, CancellationToken cancellationToken = default);
        Task LogoutAsync(int userId, string role, CancellationToken cancellationToken = default);
    }

    public class SupplierLoginResult
    {
        public bool IsSuccess { get; set; }
        public int StatusCode { get; set; } = 200;
        public string? ErrorCode { get; set; }
        public string? ErrorMessage { get; set; }
        public int? LockoutRemainingMinutes { get; set; }
        public SupplierLoginResponseDto? Response { get; set; }
    }
}
