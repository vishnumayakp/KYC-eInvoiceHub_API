using FluentValidation;
using KYC_eInvoiceHub.Business.DTOs.Auth;
using KYC_eInvoiceHub.Business.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace KYC_eInvoiceHub.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly IValidator<ChangeDefaultPasswordRequestDto> _changeDefaultValidator;
        private readonly IValidator<ChangePasswordRequestDto> _changePasswordValidator;

        public AuthController(
            IAuthService authService,
            IValidator<ChangeDefaultPasswordRequestDto> changeDefaultValidator,
            IValidator<ChangePasswordRequestDto> changePasswordValidator)
        {
            _authService = authService;
            _changeDefaultValidator = changeDefaultValidator;
            _changePasswordValidator = changePasswordValidator;
        }

        [HttpPost("admin/login")]
        [AllowAnonymous]
        [EnableRateLimiting("auth-strict")]
        public async Task<IActionResult> AdminLogin(
            [FromBody] AdminLoginRequestDto request,
            CancellationToken cancellationToken)
        {
            var result = await _authService.AdminLoginAsync(request, cancellationToken);
            if (result == null)
            {
                return Unauthorized(new { message = "Invalid username/email or password." });
            }

            return Ok(result);
        }

        [HttpPost("supplier/login")]
        [AllowAnonymous]
        [EnableRateLimiting("auth-strict")]
        public async Task<IActionResult> SupplierLogin(
            [FromBody] SupplierLoginRequestDto request,
            CancellationToken cancellationToken)
        {
            var result = await _authService.SupplierLoginAsync(request, cancellationToken);
            if (!result.IsSuccess)
            {
                if (result.StatusCode == 429)
                {
                    return StatusCode(StatusCodes.Status429TooManyRequests, new
                    {
                        code = result.ErrorCode,
                        message = result.ErrorMessage,
                        remainingMinutes = result.LockoutRemainingMinutes
                    });
                }

                if (result.StatusCode == 403)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        code = result.ErrorCode,
                        message = result.ErrorMessage
                    });
                }

                return Unauthorized(new { message = result.ErrorMessage ?? "Invalid Supplier ID or password" });
            }

            return Ok(result.Response);
        }

        [HttpPost("supplier/change-default-password")]
        [Authorize(Roles = "Supplier")]
        [EnableRateLimiting("auth-strict")]
        public async Task<IActionResult> ChangeDefaultPassword(
            [FromBody] ChangeDefaultPasswordRequestDto request,
            CancellationToken cancellationToken)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idClaim, out var supplierId))
            {
                return Unauthorized(new { message = "Invalid token claims." });
            }

            var validation = await _changeDefaultValidator.ValidateAsync(request, cancellationToken);
            if (!validation.IsValid)
            {
                return BadRequest(new
                {
                    message = "Validation failed",
                    errors = validation.Errors.Select(e => new { field = e.PropertyName, message = e.ErrorMessage })
                });
            }

            try
            {
                var response = await _authService.ChangeDefaultPasswordAsync(supplierId, request, cancellationToken);
                return Ok(response);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpPost("change-password")]
        [Authorize]
        public async Task<IActionResult> ChangePassword(
            [FromBody] ChangePasswordRequestDto request,
            CancellationToken cancellationToken)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var role = User.FindFirstValue(ClaimTypes.Role);
            if (!int.TryParse(idClaim, out var userId) || string.IsNullOrEmpty(role))
            {
                return Unauthorized(new { message = "Invalid token claims." });
            }

            // If role is Supplier, voluntary password change requires pwdChanged == true
            if (role == "Supplier")
            {
                var pwdChangedClaim = User.FindFirstValue("pwdChanged");
                if (pwdChangedClaim != "true")
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        code = "PASSWORD_CHANGE_REQUIRED",
                        message = "Default password change is required before voluntary password changes."
                    });
                }
            }

            var validation = await _changePasswordValidator.ValidateAsync(request, cancellationToken);
            if (!validation.IsValid)
            {
                return BadRequest(new
                {
                    message = "Validation failed",
                    errors = validation.Errors.Select(e => new { field = e.PropertyName, message = e.ErrorMessage })
                });
            }

            try
            {
                await _authService.ChangePasswordAsync(userId, role, request, cancellationToken);
                return Ok(new { message = "Password changed successfully." });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout(CancellationToken cancellationToken)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var role = User.FindFirstValue(ClaimTypes.Role);
            if (int.TryParse(idClaim, out var userId) && !string.IsNullOrEmpty(role))
            {
                await _authService.LogoutAsync(userId, role, cancellationToken);
            }

            return Ok(new { message = "Logged out successfully." });
        }

        [HttpGet("me")]
        [Authorize]
        public IActionResult Me()
        {
            return Ok(new
            {
                userId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                username = User.FindFirstValue(ClaimTypes.Name),
                email = User.FindFirstValue(ClaimTypes.Email),
                role = User.FindFirstValue(ClaimTypes.Role)
            });
        }
    }
}

