using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace KYC_eInvoiceHub.API.Data
{
    public static class AdminSeeder
    {
        public static async Task SeedAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AdminSeeder");

            if (await dbContext.AdminUsers.AnyAsync())
            {
                return;
            }

            var seedPassword = config["AdminSeed:Password"];
            if (string.IsNullOrWhiteSpace(seedPassword))
            {
                logger.LogWarning("AdminSeed:Password is not configured. Skipping initial admin user creation.");
                return;
            }

            var username = string.IsNullOrWhiteSpace(config["AdminSeed:Username"])
                ? "admin"
                : config["AdminSeed:Username"]!.Trim();
            var email = string.IsNullOrWhiteSpace(config["AdminSeed:Email"])
                ? "admin@safarihypermarket.ae"
                : config["AdminSeed:Email"]!.Trim();
            var fullName = string.IsNullOrWhiteSpace(config["AdminSeed:FullName"])
                ? "System Administrator"
                : config["AdminSeed:FullName"]!.Trim();

            var passwordHasher = new PasswordHasher<AdminUser>();
            var admin = new AdminUser
            {
                Username = username,
                Email = email,
                FullName = fullName,
                IsActive = true
            };

            admin.PasswordHash = passwordHasher.HashPassword(admin, seedPassword);

            dbContext.AdminUsers.Add(admin);
            await dbContext.SaveChangesAsync();
            logger.LogInformation("Initial admin user seeded from configuration.");
        }
    }
}
