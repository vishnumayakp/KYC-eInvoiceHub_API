using System.Security.Claims;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services.Export;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KYC_eInvoiceHub.API.Controllers
{
    /// <summary>
    /// Phase 13a: Supplier self-export of their own KYC form as Excel (.xlsx).
    /// Inherits [Authorize(Roles = "Supplier", Policy = "RequirePasswordChanged")] from SupplierBaseController.
    /// Never exposes Section I, History, or Risk Flags.
    /// </summary>
    [Route("api/supplier/export")]
    public class SupplierExportController : SupplierBaseController
    {
        private readonly IExcelExportService _excelExportService;

        public SupplierExportController(IExcelExportService excelExportService)
        {
            _excelExportService = excelExportService;
        }

        [HttpGet("excel")]
        [EnableRateLimiting("export")]
        public async Task<IActionResult> ExportMyFormAsExcel(CancellationToken cancellationToken)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idClaim, out var supplierId))
            {
                return Unauthorized(new { message = "Invalid token claims." });
            }

            try
            {
                var result = await _excelExportService.BuildSupplierWorkbookAsync(
                    supplierId,
                    ExportAudience.Supplier,
                    adminUserId: null,
                    cancellationToken);

                Response.Headers["X-Content-Type-Options"] = "nosniff";
                Response.Headers["Cache-Control"] = "no-store";
                return File(result.Content, ExcelExportDefaults.ExcelContentType, result.FileName);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }
    }
}
