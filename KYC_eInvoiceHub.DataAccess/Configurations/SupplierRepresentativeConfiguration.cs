using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierRepresentativeConfiguration : IEntityTypeConfiguration<SupplierRepresentative>
    {
        public void Configure(EntityTypeBuilder<SupplierRepresentative> builder)
        {
            builder.ToTable("SupplierRepresentatives");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.RoleType)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(50);
            builder.Property(x => x.Name).HasMaxLength(200);
            builder.Property(x => x.Email).HasMaxLength(200);
            builder.Property(x => x.Phone).HasMaxLength(30);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => new { x.SupplierId, x.RoleType }).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithMany(s => s.Representatives)
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
