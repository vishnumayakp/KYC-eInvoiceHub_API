using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierSectionStatusConfiguration : IEntityTypeConfiguration<SupplierSectionStatus>
    {
        public void Configure(EntityTypeBuilder<SupplierSectionStatus> builder)
        {
            builder.ToTable("SupplierSectionStatuses");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.SectionCode).IsRequired().HasMaxLength(20);
            builder.Property(x => x.Status)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(20)
                .HasDefaultValue(SectionStatus.NotStarted);
            builder.Property(x => x.LastSavedAt).HasColumnType("datetime2");

            builder.HasIndex(x => new { x.SupplierId, x.SectionCode }).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithMany(s => s.SectionStatuses)
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
