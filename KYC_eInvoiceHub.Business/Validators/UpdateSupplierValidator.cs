using FluentValidation;
using KYC_eInvoiceHub.Business.DTOs.Admin;

namespace KYC_eInvoiceHub.Business.Validators
{
    public class UpdateSupplierValidator : AbstractValidator<UpdateSupplierRequestDto>
    {
        public UpdateSupplierValidator()
        {
            RuleFor(x => x.Username)
                .NotEmpty().WithMessage("Username is required.")
                .MaximumLength(150).WithMessage("Username cannot exceed 150 characters.")
                .Must(name => string.IsNullOrWhiteSpace(name) || !StartsWithFormulaChar(name))
                .WithMessage("Username cannot start with formula characters (=, +, -, @).");

            RuleFor(x => x.Email)
                .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
                .WithMessage("Invalid email format.")
                .MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Email))
                .WithMessage("Email cannot exceed 200 characters.");
        }

        private static bool StartsWithFormulaChar(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            char first = value.TrimStart()[0];
            return first is '=' or '+' or '-' or '@';
        }
    }
}
