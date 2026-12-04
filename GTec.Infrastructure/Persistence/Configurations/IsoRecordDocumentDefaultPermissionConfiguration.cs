using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class IsoRecordDocumentDefaultPermissionConfiguration : IEntityTypeConfiguration<IsoRecordDocumentDefaultPermission>
    {
        public void Configure(EntityTypeBuilder<IsoRecordDocumentDefaultPermission> builder)
        {
            builder.ToTable("RecordDocumentDefaultPermission", "iso");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.PermissionTargetType)
                .IsRequired()
                .HasColumnType("nvarchar(50)");

            builder.Property(x => x.PermissionTargetId)
                .IsRequired()
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.CanView)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.CanDownload)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.CanCreate)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.CanEdit)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.CanVoid)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.CanManagePermission)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.Priority)
                .IsRequired()
                .HasDefaultValue(100);

            builder.Property(x => x.Description)
                .HasColumnType("nvarchar(500)");

            builder.Property(x => x.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.CreatedAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.DeletedById)
                .HasColumnType("nvarchar(450)");

            builder.HasOne(x => x.Category)
                .WithMany()
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.SourceDocument)
                .WithMany()
                .HasForeignKey(x => x.SourceDocumentId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasIndex(x => x.CategoryId)
                .HasDatabaseName("IX_RecordDocumentDefaultPermission_CategoryId");

            builder.HasIndex(x => x.SourceDocumentId)
                .HasDatabaseName("IX_RecordDocumentDefaultPermission_SourceDocumentId");

            builder.HasIndex(x => new { x.PermissionTargetType, x.PermissionTargetId })
                .HasDatabaseName("IX_RecordDocumentDefaultPermission_Target");

            builder.HasIndex(x => new
                {
                    x.CategoryId,
                    x.SourceDocumentId,
                    x.PermissionTargetType,
                    x.PermissionTargetId
                })
                .IsUnique()
                .HasFilter("[IsActive] = 1 AND [DeletedAt] IS NULL")
                .HasDatabaseName("UX_RecordDocumentDefaultPermission_ActiveRule");
        }
    }
}
