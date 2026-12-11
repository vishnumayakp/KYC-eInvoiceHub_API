using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.API.Authorization
{
    /// <summary>
    /// Single source of truth for Admin Portal RBAC policies, role names, and endpoint permission matrix.
    /// </summary>
    public static class Policies
    {
        public const string AdminPortalAccess = "AdminPortalAccess";
        public const string AdminOnly = "AdminOnly";
        public const string RequirePasswordChanged = "RequirePasswordChanged";

        public const string RoleAdmin = nameof(AdminRole.Admin);
        public const string RoleUser = nameof(AdminRole.User);
        public const string RoleSupplier = "Supplier";

        /// <summary>
        /// Controls whether User role may manage the Review Queue and Verification Dossier.
        /// Enabled: both Admin and User roles have full Review Queue privileges.
        /// </summary>
        public const bool UserCanAccessReviews = true;

        /// <summary>
        /// Single source of truth for the admin endpoint permission matrix.
        /// Key: "{HTTP_METHOD} {ROUTE_TEMPLATE}" (case-insensitive).
        /// Value: required authorization policy name (AdminPortalAccess or AdminOnly).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> AdminEndpointMatrix =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // ── Dashboard ───────────────────────────────────────────────────
                ["GET api/admin/verifications/dashboard-stats"] = AdminPortalAccess,

                // ── Suppliers (read, create & Excel import for Admin/User; edit/status/reset AdminOnly) ──
                ["GET api/admin/suppliers"] = AdminPortalAccess,
                ["GET api/admin/suppliers/{id:int}"] = AdminPortalAccess,
                ["GET api/admin/suppliers/import-template"] = AdminPortalAccess,
                ["POST api/admin/suppliers"] = AdminPortalAccess,
                ["POST api/admin/suppliers/import-excel"] = AdminPortalAccess,
                ["PUT api/admin/suppliers/{id:int}"] = AdminOnly,
                ["PATCH api/admin/suppliers/{id:int}/status"] = AdminOnly,
                ["POST api/admin/suppliers/{id:int}/reset-password"] = AdminOnly,
                ["POST api/admin/suppliers/{id:int}/resend-credentials"] = AdminOnly,
                ["POST api/admin/suppliers/export-credentials"] = AdminPortalAccess,
                ["GET api/admin/suppliers/{supplierId:int}/documents/{documentId:int}/download"] = AdminPortalAccess,
                ["GET api/admin/suppliers/{supplierId:int}/signature/download"] = AdminPortalAccess,
                ["GET api/admin/suppliers/{supplierId:int}/company-stamp/download"] = AdminPortalAccess,

                // ── Admin Users (all AdminOnly) ─────────────────────────────────
                ["POST api/admin/users"] = AdminOnly,
                ["GET api/admin/users"] = AdminOnly,
                ["GET api/admin/users/{id:int}"] = AdminOnly,
                ["PUT api/admin/users/{id:int}"] = AdminOnly,
                ["POST api/admin/users/{id:int}/reset-password"] = AdminOnly,
                ["PATCH api/admin/users/{id:int}/status"] = AdminOnly,
                ["GET api/admin/users/generate-password"] = AdminOnly,

                // ── Reviews & Verifications (Admin and User both manage Review Queue) ──
                ["GET api/admin/verifications/submitted"] = AdminPortalAccess,
                ["GET api/admin/verifications/{supplierId:int}/full-dossier"] = AdminPortalAccess,
                ["PUT api/admin/verifications/{supplierId:int}/section-i"] = AdminPortalAccess,
                ["POST api/admin/verifications/{supplierId:int}/request-info"] = AdminPortalAccess,
                ["POST api/admin/verifications/{supplierId:int}/approve"] = AdminPortalAccess,
                ["POST api/admin/verifications/{supplierId:int}/reject"] = AdminPortalAccess,
                ["POST api/admin/verifications/{supplierId:int}/documents/{documentId:int}/review"] = AdminPortalAccess,
                ["GET api/admin/verifications/{supplierId:int}/history"] = AdminPortalAccess,
                ["GET api/admin/verifications/{supplierId:int}/snapshots"] = AdminPortalAccess,
                ["GET api/admin/verifications/{supplierId:int}/snapshots/{version:int}"] = AdminPortalAccess,
                ["GET api/admin/verifications/{supplierId:int}/export/excel"] = AdminPortalAccess,
                ["GET api/admin/verifications/export/excel"] = AdminPortalAccess,
            };
    }
}
