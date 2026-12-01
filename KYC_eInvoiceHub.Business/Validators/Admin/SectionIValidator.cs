using FluentValidation;
using KYC_eInvoiceHub.Business.DTOs.Admin;
using KYC_eInvoiceHub.Business.Validation;

namespace KYC_eInvoiceHub.Business.Validators.Admin
{
    public class SectionIValidator : AbstractValidator<SectionIDto>
    {
        private static readonly HashSet<string> ValidTriStates =
            new(StringComparer.OrdinalIgnoreCase) { "Yes", "No", "NA", "NotApplicable" };

        public SectionIValidator()
        {
            RuleFor(x => x.SupplierCategory)
                .Custom((v, ctx) =>
                {
                    var msg = ValidationRules.ValidateFreeText(v, "Supplier Category", 100, required: false);
                    if (msg != null) ctx.AddFailure(msg);
                });

            RuleFor(x => x.TrnVerified)
                .Must(v => ValidTriStates.Contains(v ?? ""))
                .WithMessage("TRN Verified must be Yes, No, or NA.");

            RuleFor(x => x.PublicSourceReviewCompleted)
                .Must(v => ValidTriStates.Contains(v ?? ""))
                .WithMessage("Public Source Review Completed must be Yes, No, or NA.");

            When(x => x.AdditionalInformationRequired, () =>
            {
                RuleFor(x => x.AdditionalInformationDetails)
                    .NotEmpty().WithMessage("Additional Information Details are required when Additional Information Required is Yes.")
                    .MaximumLength(2000).WithMessage("Additional Information Details cannot exceed 2000 characters.");
            });

            When(x => !x.AdditionalInformationRequired && !string.IsNullOrWhiteSpace(x.AdditionalInformationDetails), () =>
            {
                RuleFor(x => x.AdditionalInformationDetails)
                    .MaximumLength(2000).WithMessage("Additional Information Details cannot exceed 2000 characters.");
            });

            RuleFor(x => x.PreparedBy)
                .MaximumLength(150).WithMessage("Prepared By cannot exceed 150 characters.");

            RuleFor(x => x.ReviewedBy)
                .MaximumLength(150).WithMessage("Reviewed By cannot exceed 150 characters.");

            RuleFor(x => x.ApprovedBy)
                .MaximumLength(150).WithMessage("Approved By cannot exceed 150 characters.");

            When(x => x.SupplierApproved, () =>
            {
                RuleFor(x => x.ApprovedBy)
                    .NotEmpty().WithMessage("Approved By is required when Supplier Approved is Yes.");
            });

            When(x => x.Date.HasValue && x.NextReviewDate.HasValue, () =>
            {
                RuleFor(x => x.NextReviewDate)
                    .Must((dto, next) => next!.Value.Date > dto.Date!.Value.Date)
                    .WithMessage("Next Review Date must be strictly after Date.");
            });
        }
    }
}
