using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierInternalVerificationConfiguration : IEntityTypeConfiguration<SupplierInternalVerification>
    {
        public void Configure(EntityTypeBuilder<SupplierInternalVerification> builder)
        {
            builder.ToTable("SupplierInternalVerifications");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.SupplierCategory).HasMaxLength(100);
            builder.Property(x => x.TrnVerified).IsRequired().HasConversion<string>().HasMaxLength(10);
            builder.Property(x => x.PublicSourceReviewCompleted).IsRequired().HasConversion<string>().HasMaxLength(10);
            builder.Property(x => x.AdditionalInformationDetails).HasMaxLength(2000);
            builder.Property(x => x.PreparedBy).HasMaxLength(150);
            builder.Property(x => x.ReviewedBy).HasMaxLength(150);
            builder.Property(x => x.ApprovedBy).HasMaxLength(150);
            builder.Property(x => x.ReviewDate).HasColumnType("date");
            builder.Property(x => x.NextReviewDate).HasColumnType("date");
            builder.Property(x => x.RejectionReason).HasMaxLength(1000);
            builder.Property(x => x.ReviewStartedAt).HasColumnType("datetime2");
            builder.Property(x => x.RowVersion).IsRowVersion();
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => x.SupplierId).IsUnique();
            builder.HasOne(x => x.Supplier)
                .WithOne(s => s.InternalVerification)
                .HasForeignKey<SupplierInternalVerification>(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.UpdatedByAdmin)
                .WithMany(a => a.InternalVerifications)
                .HasForeignKey(x => x.UpdatedByAdminId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.ReviewedByAdmin)
                .WithMany()
                .HasForeignKey(x => x.ReviewedByAdminId)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
