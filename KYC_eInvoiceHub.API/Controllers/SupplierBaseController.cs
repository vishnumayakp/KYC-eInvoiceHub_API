using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KYC_eInvoiceHub.API.Controllers
{
    [Authorize(Roles = "Supplier", Policy = "RequirePasswordChanged")]
    [ApiController]
    public abstract class SupplierBaseController : ControllerBase
    {
        /// <summary>
        /// The supplier id is taken ONLY from the JWT (NameIdentifier claim),
        /// never from body, query string or route.
        /// </summary>
        protected bool TryGetSupplierId(out int supplierId)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(idClaim, out supplierId);
        }
    }
}
