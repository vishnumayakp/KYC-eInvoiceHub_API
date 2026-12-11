using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KYC_eInvoiceHub.DataAccess.Configurations
{
    public class AdminUserAuditLogConfiguration : IEntityTypeConfiguration<AdminUserAuditLog>
    {
        public void Configure(EntityTypeBuilder<AdminUserAuditLog> builder)
        {
            builder.ToTable("AdminUserAuditLogs");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Action).IsRequired().HasMaxLength(50);
            builder.Property(x => x.Details).IsRequired(false).HasMaxLength(500);
            builder.Property(x => x.CreatedAt).HasColumnType("datetime2");

            builder.HasOne(x => x.TargetAdminUser)
                .WithMany()
                .HasForeignKey(x => x.TargetAdminUserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.PerformedByAdminUser)
                .WithMany()
                .HasForeignKey(x => x.PerformedByAdminUserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasIndex(x => x.TargetAdminUserId);
            builder.HasIndex(x => x.CreatedAt);
        }
    }
}
