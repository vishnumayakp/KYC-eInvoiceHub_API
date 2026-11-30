using KYC_eInvoiceHub.Business.DTOs.SupplierForm;
using KYC_eInvoiceHub.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace KYC_eInvoiceHub.API.Controllers
{
    /// <summary>
    /// Phase 6: read-only form shell endpoints. Inherits Supplier role + RequirePasswordChanged policy.
    /// </summary>
    [Route("api/supplier/form")]
    public class SupplierFormController : SupplierBaseController
    {
        private readonly IFormProgressService _formProgressService;

        public SupplierFormController(IFormProgressService formProgressService)
        {
            _formProgressService = formProgressService;
        }

        [HttpGet("status")]
        [ProducesResponseType(typeof(FormStatusResponseDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetStatus(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId))
                return Unauthorized(new { message = "Invalid token claims." });

            var result = await _formProgressService.GetFormStatusAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpGet]
        [ProducesResponseType(typeof(FormSkeletonResponseDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetForm(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId))
                return Unauthorized(new { message = "Invalid token claims." });

            var result = await _formProgressService.GetFormSkeletonAsync(supplierId, cancellationToken);
            return Ok(result);
        }
    }
}
