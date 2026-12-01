using KYC_eInvoiceHub.DataAccess.Entities;
using KYC_eInvoiceHub.DataAccess.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class SupplierDocumentConfiguration : IEntityTypeConfiguration<SupplierDocument>
    {
        public void Configure(EntityTypeBuilder<SupplierDocument> builder)
        {
            builder.ToTable("SupplierDocuments");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.DocumentTypeCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.DocumentName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.RequirementStatus).IsRequired().HasConversion<string>().HasMaxLength(20);
            builder.Property(x => x.FileName).IsRequired().HasMaxLength(255);
            builder.Property(x => x.StoredFilePath).IsRequired().HasMaxLength(500);
            builder.Property(x => x.ContentType).IsRequired().HasMaxLength(100);
            builder.Property(x => x.UploadStatus)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(20)
                .HasDefaultValue(UploadStatus.Pending);
            builder.Property(x => x.ReviewNote).HasMaxLength(500);
            builder.Property(x => x.UploadedAt).HasColumnType("datetime2");
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            builder.HasIndex(x => new { x.SupplierId, x.DocumentTypeCode });
            builder.HasOne(x => x.Supplier)
                .WithMany(s => s.Documents)
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
