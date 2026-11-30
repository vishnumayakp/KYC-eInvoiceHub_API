using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
    {
        public void Configure(EntityTypeBuilder<Supplier> builder)
        {
            builder.ToTable("Suppliers");
            builder.HasKey(x => x.SupplierId);

            builder.Property(x => x.SupplierCode).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Username).IsRequired().HasMaxLength(150);
            builder.Property(x => x.Email).HasMaxLength(200);
            builder.Property(x => x.PasswordHash).IsRequired().HasMaxLength(500);
            builder.Property(x => x.IsDefaultPassword).HasDefaultValue(true);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.OverallStatus)
                .HasConversion<string>()
                .HasMaxLength(50)
                .HasDefaultValue(OverallStatus.Draft);
            builder.Property(x => x.CredentialsEmailStatus)
                .HasConversion<string>()
                .HasMaxLength(50)
                .HasDefaultValue(CredentialsEmailStatus.NotProvided);
            builder.Property(x => x.LastLoginAt).HasColumnType("datetime2");
            builder.Property(x => x.TempPasswordExpiresAt).HasColumnType("datetime2");
            builder.Property(x => x.FailedLoginCount).HasDefaultValue(0);
            builder.Property(x => x.LockoutEnd).HasColumnType("datetime2");
            builder.Property(x => x.PasswordChangedAt).HasColumnType("datetime2");
            builder.Property(x => x.SubmittedAt).HasColumnType("datetime2");
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierCode).IsUnique();

            builder.HasOne(x => x.CreatedByAdmin)
                .WithMany(a => a.CreatedSuppliers)
                .HasForeignKey(x => x.CreatedByAdminId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
