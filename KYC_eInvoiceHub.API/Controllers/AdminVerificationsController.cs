using System.Security.Claims;
using FluentValidation;
using KYC_eInvoiceHub.API.Authorization;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services.Admin;
using KYC_eInvoiceHub.Business.Services.Export;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KYC_eInvoiceHub.API.Controllers
{
    /// <summary>
    /// Phase 11a: Admin Verification, Section I, Review Queue & Audit endpoints.
    /// Strictly Admin-only; RequirePasswordChanged policy does NOT apply.
    /// </summary>
    [Authorize(Policy = Policies.AdminPortalAccess)]
    [ApiController]
    [Route("api/admin/verifications")]
    public class AdminVerificationsController : ControllerBase
    {
        private readonly IAdminVerificationService _verificationService;
        private readonly IExcelExportService _excelExportService;

        public AdminVerificationsController(
            IAdminVerificationService verificationService,
            IExcelExportService excelExportService)
        {
            _verificationService = verificationService;
            _excelExportService = excelExportService;
        }

        private bool TryGetAdminId(out int adminId)
        {
            var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(claim, out adminId);
        }

        [HttpGet("dashboard-stats")]
        public async Task<IActionResult> GetDashboardStats(CancellationToken cancellationToken)
        {
            var stats = await _verificationService.GetDashboardStatsAsync(cancellationToken);
            return Ok(stats);
        }

        [HttpGet("submitted")]
        public async Task<IActionResult> GetSubmittedQueue([FromQuery] ReviewQueueQueryDto query, CancellationToken cancellationToken)
        {
            var result = await _verificationService.GetSubmittedQueueAsync(query, cancellationToken);
            return Ok(result);
        }

        [HttpGet("{supplierId:int}/full-dossier")]
        public async Task<IActionResult> GetFullDossier(int supplierId, CancellationToken cancellationToken)
        {
            if (!TryGetAdminId(out var adminId))
                return Unauthorized(new { message = "Invalid admin token claims." });

            try
            {
                var dossier = await _verificationService.GetFullDossierAsync(supplierId, adminId, cancellationToken);
                return Ok(dossier);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpPut("{supplierId:int}/section-i")]
        public async Task<IActionResult> SaveSectionI(int supplierId, [FromBody] SectionIDto dto, CancellationToken cancellationToken)
        {
            if (!TryGetAdminId(out var adminId))
                return Unauthorized(new { message = "Invalid admin token claims." });

            try
            {
                var saved = await _verificationService.SaveSectionIAsync(supplierId, adminId, dto, cancellationToken);
                return Ok(saved);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (ReviewClosedException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { code = "REVIEW_CLOSED", message = ex.Message });
            }
            catch (InvalidStatusTransitionException ex)
            {
                return StatusCode(StatusCodes.Status409Conflict, new { code = "INVALID_TRANSITION", message = ex.Message });
            }
            catch (ConcurrencyException ex)
            {
                return StatusCode(StatusCodes.Status409Conflict, new { code = "SECTION_CHANGED", message = ex.Message });
            }
            catch (ValidationException ex)
            {
                var errors = ex.Errors
                    .GroupBy(e => ToCamelCase(e.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                return BadRequest(new { errors });
            }
        }

        [HttpPost("{supplierId:int}/request-info")]
        public async Task<IActionResult> RequestInfo(int supplierId, [FromBody] RequestInfoBodyDto dto, CancellationToken cancellationToken)
        {
            if (!TryGetAdminId(out var adminId))
                return Unauthorized(new { message = "Invalid admin token claims." });

            try
            {
                var result = await _verificationService.RequestInfoAsync(supplierId, adminId, dto, cancellationToken);
                return Ok(result);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (InvalidStatusTransitionException ex)
            {
                return StatusCode(StatusCodes.Status409Conflict, new { code = "INVALID_TRANSITION", message = ex.Message });
            }
        }

        [HttpPost("{supplierId:int}/approve")]
        public async Task<IActionResult> Approve(int supplierId, [FromBody] ApproveSupplierBodyDto? dto, CancellationToken cancellationToken)
        {
            if (!TryGetAdminId(out var adminId))
                return Unauthorized(new { message = "Invalid admin token claims." });

            try
            {
                var result = await _verificationService.ApproveAsync(supplierId, adminId, dto, cancellationToken);
                return Ok(result);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (PrerequisitesNotMetException ex)
            {
                return BadRequest(new
                {
                    code = "PREREQUISITES_NOT_MET",
                    message = ex.Message,
                    unmetPrerequisites = ex.UnmetPrerequisites
                });
            }
            catch (InvalidStatusTransitionException ex)
            {
                return StatusCode(StatusCodes.Status409Conflict, new { code = "INVALID_TRANSITION", message = ex.Message });
            }
        }

        [HttpPost("{supplierId:int}/reject")]
        public async Task<IActionResult> Reject(int supplierId, [FromBody] RejectSupplierBodyDto dto, CancellationToken cancellationToken)
        {
            if (!AdminVerificationService.EnableRejectedStatus)
                return NotFound(new { message = "Rejection workflow is disabled." });

            if (!TryGetAdminId(out var adminId))
                return Unauthorized(new { message = "Invalid admin token claims." });

            try
            {
                var result = await _verificationService.RejectAsync(supplierId, adminId, dto, cancellationToken);
                return Ok(result);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (InvalidStatusTransitionException ex)
            {
                return StatusCode(StatusCodes.Status409Conflict, new { code = "INVALID_TRANSITION", message = ex.Message });
            }
        }

        [HttpPost("{supplierId:int}/documents/{documentId:int}/review")]
        public async Task<IActionResult> ReviewDocument(
            int supplierId,
            int documentId,
            [FromBody] DocumentReviewBodyDto dto,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminId(out var adminId))
                return Unauthorized(new { message = "Invalid admin token claims." });

            try
            {
                var result = await _verificationService.ReviewDocumentAsync(supplierId, documentId, adminId, dto, cancellationToken);
                return Ok(result);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("{supplierId:int}/history")]
        public async Task<IActionResult> GetHistory(int supplierId, CancellationToken cancellationToken)
        {
            try
            {
                var history = await _verificationService.GetHistoryAsync(supplierId, cancellationToken);
                return Ok(history);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpGet("{supplierId:int}/snapshots")]
        public async Task<IActionResult> GetSnapshots(int supplierId, CancellationToken cancellationToken)
        {
            try
            {
                var snapshots = await _verificationService.GetSnapshotsAsync(supplierId, cancellationToken);
                return Ok(snapshots);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpGet("{supplierId:int}/snapshots/{version:int}")]
        public async Task<IActionResult> GetSnapshotByVersion(int supplierId, int version, CancellationToken cancellationToken)
        {
            try
            {
                var snapshot = await _verificationService.GetSnapshotByVersionAsync(supplierId, version, cancellationToken);
                if (snapshot == null)
                    return NotFound(new { message = "Snapshot version not found." });
                return Ok(snapshot);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpGet("{supplierId:int}/export/excel")]
        [EnableRateLimiting("export")]
        public async Task<IActionResult> ExportSupplierExcel(int supplierId, CancellationToken cancellationToken)
        {
            if (!TryGetAdminId(out var adminId))
                return Unauthorized(new { message = "Invalid admin token claims." });

            try
            {
                var result = await _excelExportService.BuildSupplierWorkbookAsync(
                    supplierId,
                    ExportAudience.Admin,
                    adminUserId: adminId,
                    cancellationToken);

                Response.Headers["X-Content-Type-Options"] = "nosniff";
                Response.Headers["Cache-Control"] = "no-store";
                return File(result.Content, ExcelExportDefaults.ExcelContentType, result.FileName);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (ExportNotAvailableException ex)
            {
                return StatusCode(StatusCodes.Status409Conflict, new { code = ex.ErrorCode, message = ex.Message });
            }
        }

        [HttpGet("export/excel")]
        [EnableRateLimiting("export")]
        public async Task<IActionResult> ExportBulkExcel([FromQuery] ReviewQueueQueryDto query, CancellationToken cancellationToken)
        {
            if (!TryGetAdminId(out var adminId))
                return Unauthorized(new { message = "Invalid admin token claims." });

            try
            {
                var result = await _excelExportService.BuildBulkWorkbookAsync(
                    query,
                    adminId,
                    maxRowsOverride: null,
                    cancellationToken);

                Response.Headers["X-Content-Type-Options"] = "nosniff";
                Response.Headers["Cache-Control"] = "no-store";
                return File(result.Content, ExcelExportDefaults.ExcelContentType, result.FileName);
            }
            catch (ExportTooLargeException ex)
            {
                return BadRequest(new { code = ex.ErrorCode, message = ex.Message, rowCount = ex.RowCount, maxRows = ex.MaxRows });
            }
        }

        private static string ToCamelCase(string str)
        {
            if (string.IsNullOrEmpty(str)) return str;
            return char.ToLowerInvariant(str[0]) + str[1..];
        }
    }
}
