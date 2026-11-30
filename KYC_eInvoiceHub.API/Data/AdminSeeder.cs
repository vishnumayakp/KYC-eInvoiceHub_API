using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.API.Data
{
    public static class AdminSeeder
    {
        public static async Task SeedAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            if (await dbContext.AdminUsers.AnyAsync())
            {
                return;
            }

            var passwordHasher = new PasswordHasher<AdminUser>();
            var admin = new AdminUser
            {
                Username = "admin",
                Email = "admin@safarihypermarket.ae",
                FullName = "System Administrator",
                IsActive = true
            };

            admin.PasswordHash = passwordHasher.HashPassword(admin, "Admin@12345");

            dbContext.AdminUsers.Add(admin);
            await dbContext.SaveChangesAsync();
        }
    }
}
