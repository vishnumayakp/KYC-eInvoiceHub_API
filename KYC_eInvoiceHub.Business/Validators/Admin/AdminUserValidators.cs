using System.Text.RegularExpressions;
using FluentValidation;
using KYC_eInvoiceHub.Business.DTOs.AdminUsers;
using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.Business.Validators.Admin
{
    public static class AdminPasswordPolicy
    {
        public static readonly Regex UserNameRegex = new(@"^[A-Za-z0-9._-]+$", RegexOptions.Compiled);

        public static void ApplyPasswordRules<T>(IRuleBuilder<T, string> ruleBuilder)
        {
            ruleBuilder
                .NotEmpty().WithMessage("Password is required.")
                .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
                .MaximumLength(64).WithMessage("Password must not exceed 64 characters.")
                .Must(p => !string.IsNullOrEmpty(p) && p.Any(char.IsUpper))
                    .WithMessage("Password must contain at least one uppercase letter.")
                .Must(p => !string.IsNullOrEmpty(p) && p.Any(char.IsLower))
                    .WithMessage("Password must contain at least one lowercase letter.")
                .Must(p => !string.IsNullOrEmpty(p) && p.Any(char.IsDigit))
                    .WithMessage("Password must contain at least one digit.")
                .Must(p => !string.IsNullOrEmpty(p) && p.Any(ch => !char.IsLetterOrDigit(ch)))
                    .WithMessage("Password must contain at least one symbol.");
        }
    }

    public class CreateAdminUserRequestValidator : AbstractValidator<CreateAdminUserRequestDto>
    {
        public CreateAdminUserRequestValidator()
        {
            RuleFor(x => x.UserName)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithMessage("User name is required.")
                .Must(u => u.Trim().Length >= 4).WithMessage("User name must be at least 4 characters.")
                .Must(u => u.Trim().Length <= 50).WithMessage("User name must not exceed 50 characters.")
                .Must(u => AdminPasswordPolicy.UserNameRegex.IsMatch(u.Trim()))
                    .WithMessage("User name may contain only letters, digits, dot, underscore, and hyphen.");

            AdminPasswordPolicy.ApplyPasswordRules(RuleFor(x => x.Password));

            RuleFor(x => x.Password)
                .Must((req, pwd) =>
                    string.IsNullOrWhiteSpace(req.UserName) ||
                    !string.Equals(pwd, req.UserName.Trim(), StringComparison.OrdinalIgnoreCase))
                .WithMessage("Password must not be the same as the user name.");

            RuleFor(x => x.FullName)
                .MaximumLength(200).WithMessage("Full name must not exceed 200 characters.")
                .When(x => x.FullName != null);

            RuleFor(x => x.Role)
                .Must(r => Enum.TryParse<AdminRole>(r!.Trim(), ignoreCase: true, out _))
                .WithMessage("Role must be either Admin or User.")
                .When(x => !string.IsNullOrWhiteSpace(x.Role));
        }
    }

    public class UpdateAdminUserRequestValidator : AbstractValidator<UpdateAdminUserRequestDto>
    {
        public UpdateAdminUserRequestValidator()
        {
            RuleFor(x => x.FullName)
                .MaximumLength(200).WithMessage("Full name must not exceed 200 characters.")
                .When(x => x.FullName != null);

            RuleFor(x => x.Role)
                .Must(r => Enum.TryParse<AdminRole>(r!.Trim(), ignoreCase: true, out _))
                .WithMessage("Role must be either Admin or User.")
                .When(x => !string.IsNullOrWhiteSpace(x.Role));
        }
    }

    public class ResetAdminPasswordRequestValidator : AbstractValidator<ResetAdminPasswordRequestDto>
    {
        public ResetAdminPasswordRequestValidator()
        {
            AdminPasswordPolicy.ApplyPasswordRules(RuleFor(x => x.NewPassword));
        }
    }
}
