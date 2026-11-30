using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierDeclarationConfiguration : IEntityTypeConfiguration<SupplierDeclaration>
    {
        public void Configure(EntityTypeBuilder<SupplierDeclaration> builder)
        {
            builder.ToTable("SupplierDeclarations");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.AuthorisedSignatoryName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.Designation).IsRequired().HasMaxLength(150);
            builder.Property(x => x.SignatureFilePath).IsRequired().HasMaxLength(500);
            builder.Property(x => x.DeclarationDate).HasColumnType("date");
            builder.Property(x => x.CompanyStampFilePath).IsRequired().HasMaxLength(500);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierId).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithOne(s => s.Declaration)
                .HasForeignKey<SupplierDeclaration>(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
