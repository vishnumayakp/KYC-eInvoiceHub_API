using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierLegalInformationConfiguration : IEntityTypeConfiguration<SupplierLegalInformation>
    {
        public void Configure(EntityTypeBuilder<SupplierLegalInformation> builder)
        {
            builder.ToTable("SupplierLegalInformation");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.LegalName).IsRequired().HasMaxLength(250);
            builder.Property(x => x.TradingName).HasMaxLength(250);
            builder.Property(x => x.LegalForm).IsRequired().HasMaxLength(100);
            builder.Property(x => x.CountryOfIncorporation).IsRequired().HasMaxLength(100);
            builder.Property(x => x.TradeLicenceNumber).IsRequired().HasMaxLength(100);
            builder.Property(x => x.LicenceIssuingAuthority).IsRequired().HasMaxLength(200);
            builder.Property(x => x.LicenceIssueDate).HasColumnType("date");
            builder.Property(x => x.LicenceExpiryDate).HasColumnType("date");
            builder.Property(x => x.CertificateOfIncorporationNumber).HasMaxLength(100);
            builder.Property(x => x.CorporateTaxNumber).IsRequired().HasMaxLength(100);
            builder.Property(x => x.VatRegistrationNumber).HasMaxLength(50);
            builder.Property(x => x.Website).IsRequired().HasMaxLength(250);
            builder.Property(x => x.MainTelephoneNumber).IsRequired().HasMaxLength(30);
            builder.Property(x => x.GeneralEmailAddress).IsRequired().HasMaxLength(200);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierId).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithOne(s => s.LegalInformation)
                .HasForeignKey<SupplierLegalInformation>(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
