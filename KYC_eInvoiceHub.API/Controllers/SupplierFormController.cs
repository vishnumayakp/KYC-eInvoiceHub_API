using FluentValidation;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services;
using Microsoft.AspNetCore.Mvc;

namespace KYC_eInvoiceHub.API.Controllers
{
    /// <summary>
    /// Phase 6, 7 & 8: Form status, skeleton, sections, documents and signature/stamp endpoints.
    /// Inherits Supplier role + RequirePasswordChanged policy.
    /// </summary>
    [Route("api/supplier/form")]
    public class SupplierFormController : SupplierBaseController
    {
        private readonly IFormProgressService _formProgressService;
        private readonly ISectionService<HeaderSectionDto> _headerService;
        private readonly ISectionService<SectionA1Dto> _a1Service;
        private readonly ISectionService<SectionA2Dto> _a2Service;
        private readonly ISectionService<SectionA3Dto> _a3Service;
        private readonly ISectionService<SectionBDto> _bService;
        private readonly ISectionService<SectionCDto> _cService;
        private readonly ISectionService<SectionDDto> _dService;
        private readonly ISectionService<SectionEDto> _eService;
        private readonly ISectionService<SectionFDto> _fService;
        private readonly ISectionService<SectionHDto> _hService;
        private readonly IDocumentService _documentService;
        private readonly ISubmissionService _submissionService;

        public SupplierFormController(
            IFormProgressService formProgressService,
            ISectionService<HeaderSectionDto> headerService,
            ISectionService<SectionA1Dto> a1Service,
            ISectionService<SectionA2Dto> a2Service,
            ISectionService<SectionA3Dto> a3Service,
            ISectionService<SectionBDto> bService,
            ISectionService<SectionCDto> cService,
            ISectionService<SectionDDto> dService,
            ISectionService<SectionEDto> eService,
            ISectionService<SectionFDto> fService,
            ISectionService<SectionHDto> hService,
            IDocumentService documentService,
            ISubmissionService submissionService)
        {
            _formProgressService = formProgressService;
            _headerService = headerService;
            _a1Service = a1Service;
            _a2Service = a2Service;
            _a3Service = a3Service;
            _bService = bService;
            _cService = cService;
            _dService = dService;
            _eService = eService;
            _fService = fService;
            _hService = hService;
            _documentService = documentService;
            _submissionService = submissionService;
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

        [HttpPost("submit")]
        [ProducesResponseType(typeof(SubmitFormResponseDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> SubmitForm(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId))
                return Unauthorized(new { message = "Invalid token claims." });

            try
            {
                var result = await _submissionService.SubmitAsync(supplierId, cancellationToken);
                return Ok(result);
            }
            catch (InvalidSubmissionStateException ex)
            {
                return StatusCode(StatusCodes.Status409Conflict, new
                {
                    code = ex.Code,
                    message = ex.Message
                });
            }
            catch (SubmissionValidationException ex)
            {
                return BadRequest(ex.Report);
            }
        }

        // ─── Header ─────────────────────────────────────────────────────────────

        [HttpGet("header")]
        public async Task<IActionResult> GetHeader(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _headerService.GetAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPut("header")]
        public async Task<IActionResult> SaveHeader([FromBody] HeaderSectionDto dto, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            return await ExecuteSaveAsync(() => _headerService.SaveAsync(supplierId, dto, cancellationToken));
        }

        // ─── Section A1 ─────────────────────────────────────────────────────────

        [HttpGet("section-a1")]
        public async Task<IActionResult> GetSectionA1(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _a1Service.GetAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPut("section-a1")]
        public async Task<IActionResult> SaveSectionA1([FromBody] SectionA1Dto dto, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            return await ExecuteSaveAsync(() => _a1Service.SaveAsync(supplierId, dto, cancellationToken));
        }

        // ─── Section A2 ─────────────────────────────────────────────────────────

        [HttpGet("section-a2")]
        public async Task<IActionResult> GetSectionA2(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _a2Service.GetAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPut("section-a2")]
        public async Task<IActionResult> SaveSectionA2([FromBody] SectionA2Dto dto, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            return await ExecuteSaveAsync(() => _a2Service.SaveAsync(supplierId, dto, cancellationToken));
        }

        // ─── Section A3 ─────────────────────────────────────────────────────────

        [HttpGet("section-a3")]
        public async Task<IActionResult> GetSectionA3(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _a3Service.GetAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPut("section-a3")]
        public async Task<IActionResult> SaveSectionA3([FromBody] SectionA3Dto dto, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            return await ExecuteSaveAsync(() => _a3Service.SaveAsync(supplierId, dto, cancellationToken));
        }

        // ─── Section B ──────────────────────────────────────────────────────────

        [HttpGet("section-b")]
        public async Task<IActionResult> GetSectionB(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _bService.GetAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPut("section-b")]
        public async Task<IActionResult> SaveSectionB([FromBody] SectionBDto dto, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            return await ExecuteSaveAsync(() => _bService.SaveAsync(supplierId, dto, cancellationToken));
        }

        // ─── Section C ──────────────────────────────────────────────────────────

        [HttpGet("section-c")]
        public async Task<IActionResult> GetSectionC(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _cService.GetAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPut("section-c")]
        public async Task<IActionResult> SaveSectionC([FromBody] SectionCDto dto, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            return await ExecuteSaveAsync(() => _cService.SaveAsync(supplierId, dto, cancellationToken));
        }

        // ─── Section D ──────────────────────────────────────────────────────────

        [HttpGet("section-d")]
        public async Task<IActionResult> GetSectionD(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _dService.GetAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPut("section-d")]
        public async Task<IActionResult> SaveSectionD([FromBody] SectionDDto dto, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            return await ExecuteSaveAsync(() => _dService.SaveAsync(supplierId, dto, cancellationToken));
        }

        // ─── Section E ──────────────────────────────────────────────────────────

        [HttpGet("section-e")]
        public async Task<IActionResult> GetSectionE(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _eService.GetAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPut("section-e")]
        public async Task<IActionResult> SaveSectionE([FromBody] SectionEDto dto, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            return await ExecuteSaveAsync(() => _eService.SaveAsync(supplierId, dto, cancellationToken));
        }

        // ─── Section F ──────────────────────────────────────────────────────────

        [HttpGet("section-f")]
        public async Task<IActionResult> GetSectionF(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _fService.GetAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPut("section-f")]
        public async Task<IActionResult> SaveSectionF([FromBody] SectionFDto dto, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            return await ExecuteSaveAsync(() => _fService.SaveAsync(supplierId, dto, cancellationToken));
        }

        // ─── Section H ──────────────────────────────────────────────────────────

        [HttpGet("section-h")]
        public async Task<IActionResult> GetSectionH(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _hService.GetAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPut("section-h")]
        public async Task<IActionResult> SaveSectionH([FromBody] SectionHDto dto, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            return await ExecuteSaveAsync(() => _hService.SaveAsync(supplierId, dto, cancellationToken));
        }

        // ─── Section G: Documents ───────────────────────────────────────────────

        [HttpGet("section-g")]
        public async Task<IActionResult> GetSectionG(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            var result = await _documentService.GetSectionGAsync(supplierId, cancellationToken);
            return Ok(result);
        }

        [HttpPost("section-g/upload")]
        public async Task<IActionResult> UploadDocument([FromForm] string documentTypeCode, [FromForm] IFormFile file, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            if (string.IsNullOrWhiteSpace(documentTypeCode)) return BadRequest(new { message = "Document type code is required." });
            if (file == null || file.Length == 0) return BadRequest(new { message = "File is required." });

            try
            {
                var result = await _documentService.UploadDocumentAsync(supplierId, documentTypeCode, file, cancellationToken);
                return Ok(result);
            }
            catch (FormLockedException)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { code = "FORM_LOCKED", message = "Form is locked." });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpDelete("section-g/{documentId:int}")]
        public async Task<IActionResult> DeleteDocument(int documentId, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });

            try
            {
                var deleted = await _documentService.DeleteDocumentAsync(supplierId, documentId, cancellationToken);
                if (!deleted) return NotFound(new { message = "Document not found." });
                return Ok(new { success = true });
            }
            catch (FormLockedException)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { code = "FORM_LOCKED", message = "Form is locked." });
            }
        }

        [HttpGet("section-g/{documentId:int}/download")]
        public async Task<IActionResult> DownloadDocument(int documentId, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });

            try
            {
                var fileResult = await _documentService.DownloadDocumentAsync(supplierId, documentId, isAdmin: false, cancellationToken);
                Response.Headers.Append("X-Content-Type-Options", "nosniff");
                return File(fileResult.Stream, fileResult.ContentType, fileResult.FileName);
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { message = "Document not found." });
            }
        }

        // ─── Section H: Signature & Company Stamp ───────────────────────────────

        [HttpPost("signature")]
        public async Task<IActionResult> UploadSignature([FromForm] IFormFile? file, [FromForm] string? base64Png, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });

            try
            {
                var key = await _documentService.UploadSignatureAsync(supplierId, file, base64Png, cancellationToken);
                return Ok(new { success = true, uploaded = true });
            }
            catch (FormLockedException)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { code = "FORM_LOCKED", message = "Form is locked." });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpDelete("signature")]
        public async Task<IActionResult> DeleteSignature(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });

            try
            {
                var deleted = await _documentService.DeleteSignatureAsync(supplierId, cancellationToken);
                if (!deleted) return NotFound(new { message = "Signature not found." });
                return Ok(new { success = true });
            }
            catch (FormLockedException)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { code = "FORM_LOCKED", message = "Form is locked." });
            }
        }

        [HttpGet("signature")]
        public async Task<IActionResult> DownloadSignature(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });

            try
            {
                var fileResult = await _documentService.DownloadSignatureAsync(supplierId, isAdmin: false, cancellationToken);
                Response.Headers.Append("X-Content-Type-Options", "nosniff");
                return File(fileResult.Stream, fileResult.ContentType, fileResult.FileName);
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { message = "Signature not found." });
            }
        }

        [HttpPost("company-stamp")]
        public async Task<IActionResult> UploadCompanyStamp([FromForm] IFormFile file, CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });
            if (file == null || file.Length == 0) return BadRequest(new { message = "File is required." });

            try
            {
                var key = await _documentService.UploadCompanyStampAsync(supplierId, file, cancellationToken);
                return Ok(new { success = true, uploaded = true });
            }
            catch (FormLockedException)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { code = "FORM_LOCKED", message = "Form is locked." });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpDelete("company-stamp")]
        public async Task<IActionResult> DeleteCompanyStamp(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });

            try
            {
                var deleted = await _documentService.DeleteCompanyStampAsync(supplierId, cancellationToken);
                if (!deleted) return NotFound(new { message = "Company stamp not found." });
                return Ok(new { success = true });
            }
            catch (FormLockedException)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { code = "FORM_LOCKED", message = "Form is locked." });
            }
        }

        [HttpGet("company-stamp")]
        public async Task<IActionResult> DownloadCompanyStamp(CancellationToken cancellationToken)
        {
            if (!TryGetSupplierId(out var supplierId)) return Unauthorized(new { message = "Invalid token claims." });

            try
            {
                var fileResult = await _documentService.DownloadCompanyStampAsync(supplierId, isAdmin: false, cancellationToken);
                Response.Headers.Append("X-Content-Type-Options", "nosniff");
                return File(fileResult.Stream, fileResult.ContentType, fileResult.FileName);
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { message = "Company stamp not found." });
            }
        }

        // ─── Shared Save Handler ─────────────────────────────────────────────────

        private async Task<IActionResult> ExecuteSaveAsync<T>(Func<Task<T>> saveAction)
        {
            try
            {
                var result = await saveAction();
                return Ok(result);
            }
            catch (FormLockedException)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    code = "FORM_LOCKED",
                    message = "Your form has been submitted and is locked while under review."
                });
            }
            catch (ConcurrencyException)
            {
                return StatusCode(StatusCodes.Status409Conflict, new
                {
                    code = "SECTION_CHANGED",
                    message = "This section was modified in another session. Please reload to see the latest changes."
                });
            }
            catch (ValidationException ex)
            {
                var errors = ex.Errors
                    .GroupBy(e => ToCamelCase(e.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

                return BadRequest(new { errors });
            }
        }

        private static string ToCamelCase(string str)
        {
            if (string.IsNullOrEmpty(str)) return str;
            return char.ToLowerInvariant(str[0]) + str.Substring(1);
        }
    }
}
