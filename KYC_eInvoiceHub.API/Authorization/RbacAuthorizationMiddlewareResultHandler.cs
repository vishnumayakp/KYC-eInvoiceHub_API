using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace KYC_eInvoiceHub.API.Authorization
{
    /// <summary>
    /// Returns structured JSON 403 responses distinguishing PASSWORD_CHANGE_REQUIRED from INSUFFICIENT_ROLE.
    /// </summary>
    public class RbacAuthorizationMiddlewareResultHandler : IAuthorizationMiddlewareResultHandler
    {
        private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

        public async Task HandleAsync(
            RequestDelegate next,
            HttpContext context,
            AuthorizationPolicy policy,
            PolicyAuthorizationResult authorizeResult)
        {
            if (authorizeResult.Forbidden)
            {
                var failedPasswordRequirement = authorizeResult.AuthorizationFailure?.FailedRequirements
                    .OfType<PasswordChangedRequirement>()
                    .Any() == true;

                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";

                var payload = failedPasswordRequirement
                    ? JsonSerializer.Serialize(new
                    {
                        code = "PASSWORD_CHANGE_REQUIRED",
                        message = "You must change your default password before accessing this resource."
                    })
                    : JsonSerializer.Serialize(new
                    {
                        code = "INSUFFICIENT_ROLE",
                        message = "You do not have permission to perform this action."
                    });

                await context.Response.WriteAsync(payload);
                return;
            }

            await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
        }
    }
}
