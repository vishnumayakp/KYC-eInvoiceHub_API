using System.Security.Claims;
using KYC_eInvoiceHub.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.API.Authorization
{
    public class PasswordChangedRequirement : IAuthorizationRequirement
    {
    }

    public class PasswordChangedHandler : AuthorizationHandler<PasswordChangedRequirement>
    {
        private readonly IServiceProvider _serviceProvider;

        public PasswordChangedHandler(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            PasswordChangedRequirement requirement)
        {
            var user = context.User;
            if (!user.Identity?.IsAuthenticated ?? true)
            {
                return;
            }

            var role = user.FindFirstValue(ClaimTypes.Role);

            // Admins are never blocked by this policy
            if (role == "Admin")
            {
                context.Succeed(requirement);
                return;
            }

            // Must be role Supplier
            if (role != "Supplier")
            {
                return;
            }

            // Check claim
            var pwdChangedClaim = user.FindFirstValue("pwdChanged");
            if (pwdChangedClaim != "true")
            {
                return;
            }

            // Check database to ensure tokens issued before reset are invalidated
            var idClaim = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idClaim, out var supplierId))
            {
                return;
            }

            using var scope = _serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var isDefault = await db.Suppliers
                .Where(s => s.SupplierId == supplierId)
                .Select(s => s.IsDefaultPassword)
                .FirstOrDefaultAsync();

            if (!isDefault)
            {
                context.Succeed(requirement);
            }
        }
    }
}

