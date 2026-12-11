using FluentValidation;
using KYC_eInvoiceHub.API.Authorization;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace KYC_eInvoiceHub.API.Controllers
{
    [Authorize(Policy = Policies.AdminPortalAccess)]
    [ApiController]
    [Route("api/admin/suppliers")]
    public class AdminSuppliersController : ControllerBase
    {
        private readonly ISupplierAccountService _supplierService;
        private readonly IValidator<CreateSupplierRequestDto> _createValidator;
        private readonly IValidator<UpdateSupplierRequestDto> _updateValidator;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AdminSuppliersController> _logger;
        private readonly Business.Services.IDocumentService _documentService;

        public AdminSuppliersController(
            ISupplierAccountService supplierService,
            IValidator<CreateSupplierRequestDto> createValidator,
            IValidator<UpdateSupplierRequestDto> updateValidator,
            IConfiguration configuration,
            ILogger<AdminSuppliersController> logger,
            Business.Services.IDocumentService documentService)
        {
            _supplierService = supplierService;
            _createValidator = createValidator;
            _updateValidator = updateValidator;
            _configuration = configuration;
            _logger = logger;
            _documentService = documentService;
        }

        private int? GetCurrentAdminId()
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(idClaim, out var id) ? id : null;
        }

        // POST /api/admin/suppliers
        [HttpPost]
        public async Task<IActionResult> CreateSupplier([FromBody] CreateSupplierRequestDto dto)
        {
            var validation = await _createValidator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return BadRequest(new
                {
                    status = 400,
                    message = "Validation failed",
                    errors = validation.Errors.Select(e => new { field = e.PropertyName, message = e.ErrorMessage })
                });
            }

            try
            {
                var adminId = GetCurrentAdminId();
                var result = await _supplierService.CreateAsync(dto.SupplierCode, dto.Username, dto.Email, adminId);
                return StatusCode(StatusCodes.Status201Created, result);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { status = 409, message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { status = 400, message = ex.Message });
            }
        }

        // POST /api/admin/suppliers/import-excel
        [HttpPost("import-excel")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> ImportExcel(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(new { status = 400, message = "Please select an Excel file to upload." });
            }

            // Max size check from FileUpload settings
            int maxSizeMb = _configuration.GetValue<int?>("FileUpload:MaxSizeMB") ?? 5;
            if (file.Length > (long)maxSizeMb * 1024 * 1024)
            {
                return BadRequest(new { status = 400, message = $"The uploaded file exceeds the {maxSizeMb} MB size limit." });
            }

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (extension != ".xlsx")
            {
                return BadRequest(new { status = 400, message = "Only Excel (.xlsx) files are supported." });
            }

            var allowedContentTypes = new[]
            {
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "application/octet-stream"
            };
            if (!string.IsNullOrWhiteSpace(file.ContentType) &&
                !allowedContentTypes.Contains(file.ContentType.ToLowerInvariant()))
            {
                return BadRequest(new { status = 400, message = "Invalid content type. Only .xlsx files are allowed." });
            }

            try
            {
                var adminId = GetCurrentAdminId();
                using var stream = file.OpenReadStream();
                var summary = await _supplierService.ImportFromExcelAsync(stream, adminId);
                return Ok(summary);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { status = 400, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error processing Excel import.");
                return StatusCode(500, new { status = 500, message = "An error occurred while processing the Excel import." });
            }
        }

        // GET /api/admin/suppliers/import-template
        [HttpGet("import-template")]
        public async Task<IActionResult> GetImportTemplate()
        {
            var bytes = await _supplierService.GenerateTemplateAsync();
            return File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "Supplier_Import_Template.xlsx");
        }

        // GET /api/admin/suppliers
        [HttpGet]
        public async Task<IActionResult> GetPagedSuppliers(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] string? search = null,
            [FromQuery] string? status = null,
            [FromQuery] bool? isActive = null,
            [FromQuery] bool? neverLoggedIn = null)
        {
            var result = await _supplierService.GetPagedAsync(page, pageSize, search, status, isActive, neverLoggedIn);
            return Ok(result);
        }

        // GET /api/admin/suppliers/{id}
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetSupplierById(int id)
        {
            var supplier = await _supplierService.GetByIdAsync(id);
            if (supplier == null)
            {
                return NotFound(new { status = 404, message = $"Supplier with ID {id} was not found." });
            }

            return Ok(supplier);
        }

        // PUT /api/admin/suppliers/{id}
        [HttpPut("{id:int}")]
        [Authorize(Policy = Policies.AdminOnly)]
        public async Task<IActionResult> UpdateSupplier(int id, [FromBody] UpdateSupplierRequestDto dto)
        {
            var validation = await _updateValidator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return BadRequest(new
                {
                    status = 400,
                    message = "Validation failed",
                    errors = validation.Errors.Select(e => new { field = e.PropertyName, message = e.ErrorMessage })
                });
            }

            try
            {
                var adminId = GetCurrentAdminId();
                var updated = await _supplierService.UpdateAsync(id, dto, adminId);
                if (updated == null)
                {
                    return NotFound(new { status = 404, message = $"Supplier with ID {id} was not found." });
                }

                return Ok(updated);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { status = 400, message = ex.Message });
            }
        }

        // PATCH /api/admin/suppliers/{id}/status
        [HttpPatch("{id:int}/status")]
        [Authorize(Policy = Policies.AdminOnly)]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateStatusRequestDto dto)
        {
            var adminId = GetCurrentAdminId();
            var success = await _supplierService.SetActiveStatusAsync(id, dto.IsActive, adminId);
            if (!success)
            {
                return NotFound(new { status = 404, message = $"Supplier with ID {id} was not found." });
            }

            return Ok(new { success = true, isActive = dto.IsActive, supplierId = id });
        }

        // POST /api/admin/suppliers/{id}/reset-password
        [HttpPost("{id:int}/reset-password")]
        [Authorize(Policy = Policies.AdminOnly)]
        public async Task<IActionResult> ResetPassword(int id)
        {
            try
            {
                var adminId = GetCurrentAdminId();
                var credentials = await _supplierService.ResetPasswordAsync(id, adminId);
                return Ok(credentials);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { status = 404, message = ex.Message });
            }
        }

        // POST /api/admin/suppliers/{id}/resend-credentials
        [HttpPost("{id:int}/resend-credentials")]
        [Authorize(Policy = Policies.AdminOnly)]
        public async Task<IActionResult> ResendCredentials(int id)
        {
            try
            {
                var adminId = GetCurrentAdminId();
                var credentials = await _supplierService.ResendCredentialsAsync(id, adminId);
                return Ok(credentials);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { status = 404, message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { status = 400, message = ex.Message });
            }
        }

        // POST /api/admin/suppliers/export-credentials
        [HttpPost("export-credentials")]
        public async Task<IActionResult> ExportCredentials([FromBody] List<ExportCredentialItemDto> credentials)
        {
            if (credentials == null || credentials.Count == 0)
            {
                return BadRequest(new { status = 400, message = "No credentials provided to export." });
            }

            var bytes = await _supplierService.ExportCredentialsToExcelAsync(credentials);
            return File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "Supplier_Credentials.xlsx");
        }

        // GET /api/admin/suppliers/{supplierId}/documents/{documentId}/download
        [HttpGet("{supplierId:int}/documents/{documentId:int}/download")]
        public async Task<IActionResult> DownloadSupplierDocument(int supplierId, int documentId, CancellationToken cancellationToken)
        {
            try
            {
                var fileResult = await _documentService.DownloadDocumentAsync(supplierId, documentId, isAdmin: true, cancellationToken);
                Response.Headers.Append("X-Content-Type-Options", "nosniff");
                return File(fileResult.Stream, fileResult.ContentType, fileResult.FileName);
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { status = 404, message = "Document not found." });
            }
        }

        // GET /api/admin/suppliers/{supplierId}/signature/download
        [HttpGet("{supplierId:int}/signature/download")]
        public async Task<IActionResult> DownloadSupplierSignature(int supplierId, CancellationToken cancellationToken)
        {
            try
            {
                var fileResult = await _documentService.DownloadSignatureAsync(supplierId, isAdmin: true, cancellationToken);
                Response.Headers.Append("X-Content-Type-Options", "nosniff");
                return File(fileResult.Stream, fileResult.ContentType, fileResult.FileName);
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { status = 404, message = "Signature not found." });
            }
        }

        // GET /api/admin/suppliers/{supplierId}/company-stamp/download
        [HttpGet("{supplierId:int}/company-stamp/download")]
        public async Task<IActionResult> DownloadSupplierCompanyStamp(int supplierId, CancellationToken cancellationToken)
        {
            try
            {
                var fileResult = await _documentService.DownloadCompanyStampAsync(supplierId, isAdmin: true, cancellationToken);
                Response.Headers.Append("X-Content-Type-Options", "nosniff");
                return File(fileResult.Stream, fileResult.ContentType, fileResult.FileName);
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { status = 404, message = "Company stamp not found." });
            }
        }
    }
}
