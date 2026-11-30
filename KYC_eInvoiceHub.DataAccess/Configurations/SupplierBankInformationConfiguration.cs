using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierBankInformationConfiguration : IEntityTypeConfiguration<SupplierBankInformation>
    {
        public void Configure(EntityTypeBuilder<SupplierBankInformation> builder)
        {
            builder.ToTable("SupplierBankInformation");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.BankName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.BankCountry).IsRequired().HasMaxLength(100);
            builder.Property(x => x.AccountHolderName).IsRequired().HasMaxLength(250);
            builder.Property(x => x.IBAN).IsRequired().HasMaxLength(34);
            builder.Property(x => x.AccountNumber).HasMaxLength(50);
            builder.Property(x => x.SwiftBic).IsRequired().HasMaxLength(11);
            builder.Property(x => x.Currency).IsRequired().HasMaxLength(10);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierId).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithOne(s => s.BankInformation)
                .HasForeignKey<SupplierBankInformation>(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
