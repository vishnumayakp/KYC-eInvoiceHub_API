using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierSubmissionSnapshotConfiguration : IEntityTypeConfiguration<SupplierSubmissionSnapshot>
    {
        public void Configure(EntityTypeBuilder<SupplierSubmissionSnapshot> builder)
        {
            builder.ToTable("SupplierSubmissionSnapshots");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Version).IsRequired();
            builder.Property(x => x.SubmissionReference).IsRequired().HasMaxLength(100);
            builder.Property(x => x.SubmittedAt).IsRequired().HasColumnType("datetime2");
            builder.Property(x => x.DataJson).IsRequired().HasColumnType("nvarchar(max)");
            builder.Property(x => x.DataHash).IsRequired().HasMaxLength(64);

            builder.HasIndex(x => new { x.SupplierId, x.Version }).IsUnique();
            builder.HasIndex(x => x.SubmissionReference).IsUnique();

            builder.HasOne(x => x.Supplier)
                .WithMany(s => s.SubmissionSnapshots)
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
