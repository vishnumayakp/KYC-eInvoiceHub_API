using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierEnhancedVerificationConfiguration : IEntityTypeConfiguration<SupplierEnhancedVerification>
    {
        public void Configure(EntityTypeBuilder<SupplierEnhancedVerification> builder)
        {
            builder.ToTable("SupplierEnhancedVerification");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Threshold375kMet).IsRequired().HasConversion<string>().HasMaxLength(30);
            builder.Property(x => x.UaeBankConfirmationAttached).IsRequired().HasConversion<string>().HasMaxLength(30);
            builder.Property(x => x.PublicWebsiteAvailable).IsRequired().HasConversion<string>().HasMaxLength(30);
            builder.Property(x => x.ClientReferencesAvailable).IsRequired().HasConversion<string>().HasMaxLength(30);
            builder.Property(x => x.PublicInfoReviewed).IsRequired().HasConversion<string>().HasMaxLength(30);
            builder.Property(x => x.AdverseInfoIdentified).IsRequired().HasConversion<string>().HasMaxLength(30);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierId).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithOne(s => s.EnhancedVerification)
                .HasForeignKey<SupplierEnhancedVerification>(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
