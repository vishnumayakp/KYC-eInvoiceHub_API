using System.Security.Claims;
using FluentValidation;
using FluentValidation.Results;
using KYC_eInvoiceHub.API.Authorization;
using KYC_eInvoiceHub.Business.DTOs.AdminUsers;
using KYC_eInvoiceHub.Business.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KYC_eInvoiceHub.API.Controllers
{
    [ApiController]
    [Route("api/admin/users")]
    [Authorize(Policy = Policies.AdminOnly)]
    public class AdminUsersController : ControllerBase
    {
        private readonly IAdminUserService _adminUserService;
        private readonly IValidator<CreateAdminUserRequestDto> _createValidator;
        private readonly IValidator<UpdateAdminUserRequestDto> _updateValidator;
        private readonly IValidator<ResetAdminPasswordRequestDto> _resetPasswordValidator;

        public AdminUsersController(
            IAdminUserService adminUserService,
            IValidator<CreateAdminUserRequestDto> createValidator,
            IValidator<UpdateAdminUserRequestDto> updateValidator,
            IValidator<ResetAdminPasswordRequestDto> resetPasswordValidator)
        {
            _adminUserService = adminUserService;
            _createValidator = createValidator;
            _updateValidator = updateValidator;
            _resetPasswordValidator = resetPasswordValidator;
        }

        private bool TryGetCurrentAdminId(out int adminId)
        {
            var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(claim, out adminId);
        }

        private static IActionResult ValidationProblemResponse(ValidationResult result)
        {
            var errors = result.Errors
                .GroupBy(e => ToCamelCase(e.PropertyName))
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

            return new BadRequestObjectResult(new { errors });
        }

        private static string ToCamelCase(string propertyName)
        {
            if (string.IsNullOrEmpty(propertyName)) return propertyName;
            return char.ToLowerInvariant(propertyName[0]) + propertyName[1..];
        }

        private IActionResult MapDomainException(AdminUserOperationException ex) =>
            StatusCode(ex.StatusCode, new { code = ex.ErrorCode, message = ex.Message });

        [HttpPost]
        [EnableRateLimiting("auth-strict")]
        [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status201Created)]
        public async Task<IActionResult> Create(
            [FromBody] CreateAdminUserRequestDto request,
            CancellationToken cancellationToken)
        {
            if (!TryGetCurrentAdminId(out var currentAdminId))
                return Unauthorized(new { message = "Invalid token claims." });

            var validation = await _createValidator.ValidateAsync(request, cancellationToken);
            if (!validation.IsValid)
                return ValidationProblemResponse(validation);

            try
            {
                var created = await _adminUserService.CreateAsync(request, currentAdminId, cancellationToken);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
            }
            catch (AdminUserOperationException ex)
            {
                return MapDomainException(ex);
            }
        }

        [HttpGet]
        [ProducesResponseType(typeof(PagedAdminUsersDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetList(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            [FromQuery] bool? isActive = null,
            CancellationToken cancellationToken = default)
        {
            var result = await _adminUserService.GetPagedAsync(
                new AdminUserQueryDto
                {
                    Page = page,
                    PageSize = pageSize,
                    Search = search,
                    IsActive = isActive
                },
                cancellationToken);

            return Ok(result);
        }

        [HttpGet("{id:int}")]
        [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        {
            var user = await _adminUserService.GetByIdAsync(id, cancellationToken);
            if (user == null)
                return NotFound(new { code = "NOT_FOUND", message = "Admin user not found." });

            return Ok(user);
        }

        [HttpPut("{id:int}")]
        [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> Update(
            int id,
            [FromBody] UpdateAdminUserRequestDto request,
            CancellationToken cancellationToken)
        {
            if (!TryGetCurrentAdminId(out var currentAdminId))
                return Unauthorized(new { message = "Invalid token claims." });

            var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
            if (!validation.IsValid)
                return ValidationProblemResponse(validation);

            try
            {
                var updated = await _adminUserService.UpdateAsync(id, request, currentAdminId, cancellationToken);
                return Ok(updated);
            }
            catch (AdminUserOperationException ex)
            {
                return MapDomainException(ex);
            }
        }

        [HttpPost("{id:int}/reset-password")]
        [EnableRateLimiting("auth-strict")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> ResetPassword(
            int id,
            [FromBody] ResetAdminPasswordRequestDto request,
            CancellationToken cancellationToken)
        {
            if (!TryGetCurrentAdminId(out var currentAdminId))
                return Unauthorized(new { message = "Invalid token claims." });

            var validation = await _resetPasswordValidator.ValidateAsync(request, cancellationToken);
            if (!validation.IsValid)
                return ValidationProblemResponse(validation);

            try
            {
                await _adminUserService.ResetPasswordAsync(id, request, currentAdminId, cancellationToken);
                return NoContent();
            }
            catch (AdminUserOperationException ex)
            {
                return MapDomainException(ex);
            }
        }

        [HttpPatch("{id:int}/status")]
        [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdateStatus(
            int id,
            [FromBody] UpdateAdminStatusRequestDto request,
            CancellationToken cancellationToken)
        {
            if (!TryGetCurrentAdminId(out var currentAdminId))
                return Unauthorized(new { message = "Invalid token claims." });

            try
            {
                var updated = await _adminUserService.SetStatusAsync(id, request.IsActive, currentAdminId, cancellationToken);
                return Ok(updated);
            }
            catch (AdminUserOperationException ex)
            {
                return MapDomainException(ex);
            }
        }

        [HttpGet("generate-password")]
        [ProducesResponseType(typeof(GeneratedSecretDto), StatusCodes.Status200OK)]
        public IActionResult GeneratePassword()
        {
            Response.Headers["Cache-Control"] = "no-store";
            return Ok(new GeneratedSecretDto { Value = _adminUserService.GenerateStrongPassword() });
        }
    }
}
