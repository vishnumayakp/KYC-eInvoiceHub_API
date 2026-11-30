using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierSubmissionHistoryConfiguration : IEntityTypeConfiguration<SupplierSubmissionHistory>
    {
        public void Configure(EntityTypeBuilder<SupplierSubmissionHistory> builder)
        {
            builder.ToTable("SupplierSubmissionHistory");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Action).IsRequired().HasMaxLength(100);
            builder.Property(x => x.PreviousStatus).IsRequired().HasMaxLength(50);
            builder.Property(x => x.NewStatus).IsRequired().HasMaxLength(50);
            builder.Property(x => x.Remarks).HasMaxLength(2000);
            builder.Property(x => x.PerformedByRole).IsRequired().HasMaxLength(30);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => new { x.SupplierId, x.CreatedAt }).IsDescending(false, true);
            builder.HasOne(x => x.Supplier)
                .WithMany(s => s.SubmissionHistory)
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
