using FluentValidation;
using KYC_eInvoiceHub.Business.DTOs.SupplierForm.Sections;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.Business.Services.Sections
{
    public abstract class BaseSectionService<TEntity, TDto> : ISectionService<TDto>
        where TEntity : class
        where TDto : BaseSectionDto
    {
        protected readonly AppDbContext _context;
        protected readonly IValidator<TDto> _validator;
        protected readonly string _sectionCode;

        public BaseSectionService(AppDbContext context, IValidator<TDto> validator, string sectionCode)
        {
            _context = context;
            _validator = validator;
            _sectionCode = sectionCode;
        }

        protected abstract Task<TEntity?> GetEntityAsync(int supplierId, CancellationToken cancellationToken);
        protected abstract TDto MapToDto(TEntity entity);
        protected abstract TDto CreateDefaultDto(Supplier supplier);
        protected abstract void MapToEntity(TDto dto, TEntity entity);
        protected abstract TEntity CreateNewEntity(int supplierId, TDto dto);

        protected virtual Task<Dictionary<string, string[]>> GetWarningsAsync(int supplierId, TDto savedDto, CancellationToken cancellationToken)
            => Task.FromResult(new Dictionary<string, string[]>());

        protected virtual SectionStatus DetermineSectionStatus(TEntity entity) => SectionStatus.Completed;

        protected static string? NullIfWhiteSpace(string? val) => string.IsNullOrWhiteSpace(val) ? null : val.Trim();

        protected async Task CheckFormLockedAsync(int supplierId, CancellationToken cancellationToken)
        {
            var overallStatus = await _context.Suppliers
                .AsNoTracking()
                .Where(s => s.SupplierId == supplierId)
                .Select(s => s.OverallStatus)
                .FirstOrDefaultAsync(cancellationToken);

            if (overallStatus is OverallStatus.FormSubmitted or OverallStatus.UnderAdminReview or OverallStatus.Approved or OverallStatus.Rejected)
            {
                throw new FormLockedException();
            }
        }

        public async Task<TDto> GetAsync(int supplierId, CancellationToken cancellationToken = default)
        {
            var supplier = await _context.Suppliers
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var entity = await GetEntityAsync(supplierId, cancellationToken);
            if (entity == null)
            {
                return CreateDefaultDto(supplier);
            }

            return MapToDto(entity);
        }

        public async Task<TDto> SaveAsync(int supplierId, TDto dto, CancellationToken cancellationToken = default)
        {
            await CheckFormLockedAsync(supplierId, cancellationToken);

            var validationResult = await _validator.ValidateAsync(dto, cancellationToken);
            if (!validationResult.IsValid)
            {
                throw new ValidationException(validationResult.Errors);
            }

            var supplier = await _context.Suppliers
                .Include(s => s.SectionStatuses)
                .FirstOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken)
                ?? throw new KeyNotFoundException("Supplier not found.");

            var entity = await GetEntityAsync(supplierId, cancellationToken);

            var now = DateTime.UtcNow;

            if (entity != null)
            {
                // Optimistic concurrency check using UpdatedAt
                var currentUpdatedAt = (DateTime?)entity.GetType().GetProperty("UpdatedAt")?.GetValue(entity);
                if (dto.UpdatedAt.HasValue && currentUpdatedAt.HasValue)
                {
                    // Allow tiny rounding discrepancy within 1 second if converting from ISO string
                    if (Math.Abs((dto.UpdatedAt.Value - currentUpdatedAt.Value).TotalSeconds) > 1.0)
                    {
                        throw new ConcurrencyException();
                    }
                }

                MapToEntity(dto, entity);
                entity.GetType().GetProperty("UpdatedAt")?.SetValue(entity, now);
            }
            else
            {
                entity = CreateNewEntity(supplierId, dto);
                entity.GetType().GetProperty("CreatedAt")?.SetValue(entity, now);
                entity.GetType().GetProperty("UpdatedAt")?.SetValue(entity, now);
                _context.Set<TEntity>().Add(entity);
            }

            // Update SupplierSectionStatuses row using section-specific completion rule
            var targetSectionStatus = DetermineSectionStatus(entity);
            var statusRow = supplier.SectionStatuses.FirstOrDefault(s => s.SectionCode == _sectionCode);
            if (statusRow == null)
            {
                statusRow = new SupplierSectionStatus
                {
                    SupplierId = supplierId,
                    SectionCode = _sectionCode,
                    Status = targetSectionStatus,
                    LastSavedAt = now
                };
                supplier.SectionStatuses.Add(statusRow);
            }
            else
            {
                statusRow.Status = targetSectionStatus;
                statusRow.LastSavedAt = now;
            }

            // Update OverallStatus to Draft if needed
            if (supplier.OverallStatus == OverallStatus.Draft)
            {
                supplier.UpdatedAt = now;
            }

            // Write SupplierSubmissionHistory (Action: "SectionSaved", Remarks: section code)
            _context.SupplierSubmissionHistory.Add(new SupplierSubmissionHistory
            {
                SupplierId = supplierId,
                Action = "SectionSaved",
                PreviousStatus = supplier.OverallStatus.ToString(),
                NewStatus = supplier.OverallStatus.ToString(),
                Remarks = _sectionCode,
                PerformedByRole = "Supplier",
                PerformedByUserId = supplierId,
                CreatedAt = now
            });

            await _context.SaveChangesAsync(cancellationToken);

            var savedDto = MapToDto(entity);
            savedDto.Warnings = await GetWarningsAsync(supplierId, savedDto, cancellationToken);
            return savedDto;
        }
    }
}
