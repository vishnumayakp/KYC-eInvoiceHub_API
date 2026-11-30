using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierBusinessProfileConfiguration : IEntityTypeConfiguration<SupplierBusinessProfile>
    {
        public void Configure(EntityTypeBuilder<SupplierBusinessProfile> builder)
        {
            builder.ToTable("SupplierBusinessProfiles");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.NatureOfBusiness).IsRequired().HasMaxLength(500);
            builder.Property(x => x.MainProductsServices).IsRequired().HasMaxLength(500);
            builder.Property(x => x.MainBusinessActivities).IsRequired().HasMaxLength(500);
            builder.Property(x => x.ExpectedAnnualTransactionValue).HasColumnType("decimal(18,2)");
            builder.Property(x => x.ExpectedTransactionFrequency).IsRequired().HasMaxLength(100);
            builder.Property(x => x.CurrencyNormallyUsed).IsRequired().HasMaxLength(10);
            builder.Property(x => x.MainCountriesOfOperation).IsRequired().HasMaxLength(300);
            builder.Property(x => x.IntermediaryCommercialReason).HasMaxLength(1000);
            builder.Property(x => x.ThirdPartyPaymentExplanation).HasMaxLength(1000);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierId).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithOne(s => s.BusinessProfile)
                .HasForeignKey<SupplierBusinessProfile>(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
