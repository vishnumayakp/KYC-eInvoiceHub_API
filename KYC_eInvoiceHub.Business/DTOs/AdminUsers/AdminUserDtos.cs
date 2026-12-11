namespace KYC_eInvoiceHub.Business.DTOs.AdminUsers
{
    public class AdminUserDto
    {
        public int Id { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Role { get; set; } = "Admin";
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
    }

    public class PagedAdminUsersDto
    {
        public List<AdminUserDto> Items { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public class AdminUserQueryDto
    {
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? Search { get; set; }
        public bool? IsActive { get; set; }
    }

    public class CreateAdminUserRequestDto
    {
        public string UserName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? FullName { get; set; }
        public string? Role { get; set; }
    }

    public class UpdateAdminUserRequestDto
    {
        public string? FullName { get; set; }
        public bool IsActive { get; set; }
        public string? Role { get; set; }
    }

    public class ResetAdminPasswordRequestDto
    {
        public string NewPassword { get; set; } = string.Empty;
    }

    public class UpdateAdminStatusRequestDto
    {
        public bool IsActive { get; set; }
    }

    public class GeneratedSecretDto
    {
        public string Value { get; set; } = string.Empty;
    }
}
