using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierAddressInformationConfiguration : IEntityTypeConfiguration<SupplierAddressInformation>
    {
        public void Configure(EntityTypeBuilder<SupplierAddressInformation> builder)
        {
            builder.ToTable("SupplierAddressInformation");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.RegisteredAddress).IsRequired().HasMaxLength(500);
            builder.Property(x => x.ActualPlaceOfBusiness).IsRequired().HasMaxLength(500);
            builder.Property(x => x.AddressLine1).IsRequired().HasMaxLength(250);
            builder.Property(x => x.AddressLine2).HasMaxLength(250);
            builder.Property(x => x.City).IsRequired().HasMaxLength(100);
            builder.Property(x => x.EmirateStateProvince).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Country).IsRequired().HasMaxLength(100);
            builder.Property(x => x.PostalCode).HasMaxLength(20);
            builder.Property(x => x.POBox).HasMaxLength(20);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierId).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithOne(s => s.AddressInformation)
                .HasForeignKey<SupplierAddressInformation>(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
