using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierHeaderInformationConfiguration : IEntityTypeConfiguration<SupplierHeaderInformation>
    {
        public void Configure(EntityTypeBuilder<SupplierHeaderInformation> builder)
        {
            builder.ToTable("SupplierHeaderInformation");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.SupplierName).HasMaxLength(200);
            builder.Property(x => x.DateSubmitted).HasColumnType("datetime2");
            builder.Property(x => x.RecipientCustomer).HasMaxLength(200);
            builder.Property(x => x.SupplierReferenceCode).HasMaxLength(100);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierId).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithOne(s => s.HeaderInformation)
                .HasForeignKey<SupplierHeaderInformation>(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
