using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierEInvoiceInformationConfiguration : IEntityTypeConfiguration<SupplierEInvoiceInformation>
    {
        public void Configure(EntityTypeBuilder<SupplierEInvoiceInformation> builder)
        {
            builder.ToTable("SupplierEInvoiceInformation");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.SupplierLegalNameForEInvoicing).IsRequired().HasMaxLength(250);
            builder.Property(x => x.SellerTaxIdentifierTrn).HasMaxLength(50);
            builder.Property(x => x.SellerElectronicAddress).HasMaxLength(200);
            builder.Property(x => x.ElectronicAddressSchemeId).HasMaxLength(50);
            builder.Property(x => x.LegalRegistrationIdentifier).IsRequired().HasMaxLength(100);
            builder.Property(x => x.LegalRegistrationIdentifierType).IsRequired().HasMaxLength(100);
            builder.Property(x => x.CountryCode).IsRequired().HasMaxLength(10);
            builder.Property(x => x.EmirateSubdivisionCode).HasMaxLength(20);
            builder.Property(x => x.PreferredEInvoicingContactEmail).IsRequired().HasMaxLength(200);
            builder.Property(x => x.ErpAccountingSystemUsed).HasMaxLength(150);
            builder.Property(x => x.EInvoicingServiceProvider).HasMaxLength(200);
            builder.Property(x => x.PeppolIdEndpointDetails).HasMaxLength(250);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierId).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithOne(s => s.EInvoiceInformation)
                .HasForeignKey<SupplierEInvoiceInformation>(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
