using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class IsoRecordDocumentPermissionConfiguration : IEntityTypeConfiguration<IsoRecordDocumentPermission>
    {
        public void Configure(EntityTypeBuilder<IsoRecordDocumentPermission> builder)
        {
            builder.ToTable("RecordDocumentPermission", "iso");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.PermissionTargetType).IsRequired().HasMaxLength(50);
            builder.Property(x => x.PermissionTargetId).IsRequired().HasMaxLength(450);
            builder.Property(x => x.CanView).HasDefaultValue(true);
            builder.Property(x => x.CanDownload).HasDefaultValue(false);
            builder.Property(x => x.CanEdit).HasDefaultValue(false);
            builder.Property(x => x.CanVoid).HasDefaultValue(false);
            builder.Property(x => x.CanManagePermission).HasDefaultValue(false);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);

            builder.HasIndex(x => new { x.RecordDocumentId, x.PermissionTargetType, x.PermissionTargetId }).IsUnique();
            builder.HasIndex(x => x.IsActive);

            builder.HasOne(x => x.RecordDocument)
                .WithMany(x => x.Permissions)
                .HasForeignKey(x => x.RecordDocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
