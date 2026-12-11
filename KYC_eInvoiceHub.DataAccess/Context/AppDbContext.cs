using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.DataAccess.Context
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        // Legacy template DbSet (kept so existing EmployeeRepository compiles)
        public DbSet<Employee> Employees { get; set; }

        // Master Tables
        public DbSet<AdminUser> AdminUsers { get; set; }
        public DbSet<AdminUserAuditLog> AdminUserAuditLogs { get; set; }
        public DbSet<Supplier> Suppliers { get; set; }

        // Sectional 1:1 Tables
        public DbSet<SupplierHeaderInformation> SupplierHeaderInformation { get; set; }
        public DbSet<SupplierLegalInformation> SupplierLegalInformation { get; set; }
        public DbSet<SupplierAddressInformation> SupplierAddressInformation { get; set; }
        public DbSet<SupplierEInvoiceInformation> SupplierEInvoiceInformation { get; set; }
        public DbSet<SupplierRiskInformation> SupplierRiskInformation { get; set; }
        public DbSet<SupplierBusinessProfile> SupplierBusinessProfiles { get; set; }
        public DbSet<SupplierBankInformation> SupplierBankInformation { get; set; }
        public DbSet<SupplierEnhancedVerification> SupplierEnhancedVerification { get; set; }
        public DbSet<SupplierDeclaration> SupplierDeclarations { get; set; }
        public DbSet<SupplierInternalVerification> SupplierInternalVerifications { get; set; }

        // Sectional 1:N & Workflow Tables
        public DbSet<SupplierRepresentative> SupplierRepresentatives { get; set; }
        public DbSet<SupplierDocument> SupplierDocuments { get; set; }
        public DbSet<SupplierSectionStatus> SupplierSectionStatuses { get; set; }
        public DbSet<SupplierSubmissionHistory> SupplierSubmissionHistory { get; set; }
        public DbSet<SupplierSubmissionSnapshot> SupplierSubmissionSnapshots { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var utcNow = DateTime.UtcNow;

            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.State == EntityState.Added)
                {
                    var createdProp = entry.Metadata.FindProperty("CreatedAt");
                    if (createdProp != null)
                    {
                        entry.Property("CreatedAt").CurrentValue = utcNow;
                    }

                    var updatedProp = entry.Metadata.FindProperty("UpdatedAt");
                    if (updatedProp != null)
                    {
                        entry.Property("UpdatedAt").CurrentValue = utcNow;
                    }
                }
                else if (entry.State == EntityState.Modified)
                {
                    var updatedProp = entry.Metadata.FindProperty("UpdatedAt");
                    if (updatedProp != null)
                    {
                        entry.Property("UpdatedAt").CurrentValue = utcNow;
                    }
                }
            }

            return base.SaveChangesAsync(cancellationToken);
        }
    }
}
