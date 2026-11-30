using System.Security.Claims;
using KYC_eInvoiceHub.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace KYC_eInvoiceHub.API.Controllers
{
    [Route("api/supplier")]
    public class SupplierMeController : SupplierBaseController
    {
        private readonly IAuthService _authService;

        public SupplierMeController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpGet("me")]
        public async Task<IActionResult> GetMe(CancellationToken cancellationToken)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idClaim, out var supplierId))
            {
                return Unauthorized(new { message = "Invalid token claims." });
            }

            var result = await _authService.GetSupplierMeAsync(supplierId, cancellationToken);
            return Ok(result);
        }
    }
}
