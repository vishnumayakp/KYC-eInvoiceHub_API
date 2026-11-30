using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierRiskInformationConfiguration : IEntityTypeConfiguration<SupplierRiskInformation>
    {
        public void Configure(EntityTypeBuilder<SupplierRiskInformation> builder)
        {
            builder.ToTable("SupplierRiskInformation");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.ActualPlaceCompatibleDetails).HasMaxLength(1000);
            builder.Property(x => x.CanBeVerifiedDetails).HasMaxLength(1000);
            builder.Property(x => x.ChangedAddressDetails).HasMaxLength(1000);
            builder.Property(x => x.ChangedKeyEmployeesDetails).HasMaxLength(1000);
            builder.Property(x => x.DisproportionateTransactionsDetails).HasMaxLength(1000);
            builder.Property(x => x.CommercialExplanation).HasMaxLength(2000);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierId).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithOne(s => s.RiskInformation)
                .HasForeignKey<SupplierRiskInformation>(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
